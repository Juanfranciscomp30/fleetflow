import { inject, Injectable, InjectionToken, OnDestroy } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject } from 'rxjs';
import { AUTH_TOKEN_KEY } from '../../core/auth-token.interceptor';
import { TripPosition } from './tracking.models';

export const TRACKING_HUB_URL = '/hubs/tracking';
export const POSITION_UPDATED = 'PositionUpdated';

/** Crea la conexión SignalR. Se sustituye en los tests. */
export const HUB_CONNECTION_FACTORY = new InjectionToken<() => HubConnection>('HUB_CONNECTION_FACTORY', {
  providedIn: 'root',
  factory: () => () =>
    new HubConnectionBuilder()
      .withUrl(TRACKING_HUB_URL, { accessTokenFactory: () => readToken() ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build(),
});

/** Posiciones en tiempo real del hub /hubs/tracking (spec 005). */
@Injectable({ providedIn: 'root' })
export class TrackingService implements OnDestroy {
  private readonly createConnection = inject(HUB_CONNECTION_FACTORY);
  private readonly positionsSubject = new Subject<TripPosition>();
  private connection: HubConnection | null = null;

  readonly positions$: Observable<TripPosition> = this.positionsSubject.asObservable();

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

function readToken(): string | null {
  try {
    return localStorage.getItem(AUTH_TOKEN_KEY);
  } catch {
    return null;
  }
}
