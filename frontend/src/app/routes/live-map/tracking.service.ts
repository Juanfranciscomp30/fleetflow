import { inject, Injectable, InjectionToken, OnDestroy, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { TripPosition } from './tracking.models';

export const TRACKING_HUB_URL = '/hubs/tracking';
export const POSITION_UPDATED = 'PositionUpdated';

/** Crea la conexión SignalR. Se sustituye en los tests. */
export const HUB_CONNECTION_FACTORY = new InjectionToken<() => HubConnection>(
  'HUB_CONNECTION_FACTORY',
  {
    providedIn: 'root',
    factory: () => {
      // El navegador no envía cabeceras por WebSocket: SignalR pasa el JWT de la sesión en ?access_token=.
      const auth = inject(AuthService);
      return () =>
        new HubConnectionBuilder()
          .withUrl(TRACKING_HUB_URL, {
            accessTokenFactory: () => auth.session()?.accessToken ?? '',
          })
          .withAutomaticReconnect()
          .configureLogging(LogLevel.Warning)
          .build();
    },
  },
);

export type TrackingState = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

/** Posiciones en tiempo real del hub /hubs/tracking (spec 007). */
@Injectable({ providedIn: 'root' })
export class TrackingService implements OnDestroy {
  private readonly createConnection = inject(HUB_CONNECTION_FACTORY);
  private readonly positionsSubject = new Subject<TripPosition>();
  private connection: HubConnection | null = null;

  readonly positions$: Observable<TripPosition> = this.positionsSubject.asObservable();
  readonly state = signal<TrackingState>('disconnected');
  private readonly reconnectedSubject = new Subject<void>();
  /** Emite cuando SignalR se reconecta solo tras un corte: quien escucha debe resincronizarse. */
  readonly reconnected$: Observable<void> = this.reconnectedSubject.asObservable();

  async connect(): Promise<void> {
    if (this.connection) {
      return;
    }

    const connection = this.createConnection();
    this.connection = connection;
    this.state.set('connecting');
    connection.on(POSITION_UPDATED, (position: TripPosition) => {
      if (this.connection === connection) {
        this.positionsSubject.next(position);
      }
    });
    connection.onreconnecting(() => this.setStateIfCurrent(connection, 'reconnecting'));
    connection.onreconnected(() => {
      if (this.setStateIfCurrent(connection, 'connected')) {
        this.reconnectedSubject.next();
      }
    });
    connection.onclose(() => {
      // Al cerrarse (p. ej. al caducar el JWT) se suelta la conexión para que connect() pueda crear otra.
      if (this.connection === connection) {
        this.connection = null;
        this.state.set('disconnected');
      }
    });

    try {
      await connection.start();
      this.setStateIfCurrent(connection, 'connected');
    } catch (error) {
      if (this.setStateIfCurrent(connection, 'disconnected')) {
        this.connection = null;
      }
      throw error;
    }
  }

  /** Una conexión abandonada (disconnect o sustituida) ya no cambia el estado. */
  private setStateIfCurrent(connection: HubConnection, state: TrackingState): boolean {
    if (this.connection !== connection) {
      return false;
    }
    this.state.set(state);
    return true;
  }

  async disconnect(): Promise<void> {
    const connection = this.connection;
    this.connection = null;
    this.state.set('disconnected');
    await connection?.stop();
  }

  ngOnDestroy(): void {
    void this.disconnect();
  }
}
