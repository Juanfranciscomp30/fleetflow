import { inject, Injectable, InjectionToken, OnDestroy, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { TripPosition } from './tracking.models';

export const TRACKING_HUB_URL = '/hubs/tracking';
export const POSITION_UPDATED = 'PositionUpdated';

/** Crea la conexión SignalR. Se sustituye en los tests. */
export const HUB_CONNECTION_FACTORY = new InjectionToken<() => HubConnection>('HUB_CONNECTION_FACTORY', {
  providedIn: 'root',
  factory: () => {
    // El navegador no envía cabeceras por WebSocket: SignalR pasa el JWT de la sesión en ?access_token=.
    const auth = inject(AuthService);
    return () =>
      new HubConnectionBuilder()
        .withUrl(TRACKING_HUB_URL, { accessTokenFactory: () => auth.session()?.accessToken ?? '' })
        .withAutomaticReconnect()
        .configureLogging(LogLevel.Warning)
        .build();
  },
});

export type TrackingState = 'connected' | 'reconnecting' | 'disconnected';

/** Posiciones en tiempo real del hub /hubs/tracking (spec 007). */
@Injectable({ providedIn: 'root' })
export class TrackingService implements OnDestroy {
  private readonly createConnection = inject(HUB_CONNECTION_FACTORY);
  private readonly positionsSubject = new Subject<TripPosition>();
  private connection: HubConnection | null = null;

  readonly positions$: Observable<TripPosition> = this.positionsSubject.asObservable();
  readonly state = signal<TrackingState>('disconnected');

  async connect(): Promise<void> {
    if (this.connection) {
      return;
    }

    this.connection = this.createConnection();
    this.connection.on(POSITION_UPDATED, (position: TripPosition) => this.positionsSubject.next(position));
    await this.connection.start();
  }

  async disconnect(): Promise<void> {
    const connection = this.connection;
    this.connection = null;
    await connection?.stop();
  }

  ngOnDestroy(): void {
    void this.disconnect();
  }
}
