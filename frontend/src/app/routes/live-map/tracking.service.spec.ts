import { TestBed } from '@angular/core/testing';
import { HubConnection } from '@microsoft/signalr';
import { TripPosition } from './tracking.models';
import { HUB_CONNECTION_FACTORY, POSITION_UPDATED, TrackingService } from './tracking.service';

describe('TrackingService (spec 007, CA-7)', () => {
  it('CA7_reenvia_cada_PositionUpdated_del_hub', async () => {
    const handlers: Record<string, (p: TripPosition) => void> = {};
    const connection = {
      on: vi.fn((name: string, handler: (p: TripPosition) => void) => (handlers[name] = handler)),
      start: vi.fn(() => Promise.resolve()),
      stop: vi.fn(() => Promise.resolve()),
      onreconnecting: vi.fn(),
      onreconnected: vi.fn(),
      onclose: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: HUB_CONNECTION_FACTORY, useValue: () => connection as unknown as HubConnection },
      ],
    });
    const service = TestBed.inject(TrackingService);
    const received: TripPosition[] = [];
    service.positions$.subscribe((p) => received.push(p));

    await service.connect();
    const position = { tripId: 't1', latitude: 40.4, longitude: -3.7 } as TripPosition;
    handlers[POSITION_UPDATED](position);

    expect(connection.start).toHaveBeenCalledOnce();
    expect(received).toEqual([position]);
    await service.disconnect();
    expect(connection.stop).toHaveBeenCalledOnce();
  });

  function fakeConnection(start: () => Promise<void> = () => Promise.resolve()) {
    const callbacks: Record<string, (error?: Error) => void> = {};
    return {
      callbacks,
      on: vi.fn(),
      start: vi.fn(start),
      stop: vi.fn(() => Promise.resolve()),
      onreconnecting: vi.fn((cb: (error?: Error) => void) => (callbacks['reconnecting'] = cb)),
      onreconnected: vi.fn((cb: () => void) => (callbacks['reconnected'] = cb)),
      onclose: vi.fn((cb: (error?: Error) => void) => (callbacks['close'] = cb)),
    };
  }

  it('CA7_el_estado_sigue_a_la_conexion_y_tras_cerrarse_se_puede_reconectar', async () => {
    const connections = [fakeConnection(), fakeConnection()];
    let created = 0;
    TestBed.configureTestingModule({
      providers: [
        {
          provide: HUB_CONNECTION_FACTORY,
          useValue: () => connections[created++] as unknown as HubConnection,
        },
      ],
    });
    const service = TestBed.inject(TrackingService);

    await service.connect();
    expect(service.state()).toBe('connected');
    connections[0].callbacks['reconnecting']();
    expect(service.state()).toBe('reconnecting');
    connections[0].callbacks['reconnected']();
    expect(service.state()).toBe('connected');
    connections[0].callbacks['close']();
    expect(service.state()).toBe('disconnected');

    await service.connect();
    expect(created).toBe(2);
    expect(service.state()).toBe('connected');
  });

  it('CA7_si_falla_el_arranque_un_nuevo_connect_lo_reintenta', async () => {
    const connections = [fakeConnection(() => Promise.reject(new Error('401'))), fakeConnection()];
    let created = 0;
    TestBed.configureTestingModule({
      providers: [
        {
          provide: HUB_CONNECTION_FACTORY,
          useValue: () => connections[created++] as unknown as HubConnection,
        },
      ],
    });
    const service = TestBed.inject(TrackingService);

    await expect(service.connect()).rejects.toThrow('401');
    expect(service.state()).toBe('disconnected');

    await service.connect();
    expect(created).toBe(2);
    expect(connections[1].start).toHaveBeenCalledOnce();
    expect(service.state()).toBe('connected');
  });

  it('CA7_una_conexion_abandonada_no_cambia_el_estado_ni_avisa', async () => {
    let resolveStart!: () => void;
    const connection = fakeConnection(
      () => new Promise<void>((resolve) => (resolveStart = resolve)),
    );
    TestBed.configureTestingModule({
      providers: [
        { provide: HUB_CONNECTION_FACTORY, useValue: () => connection as unknown as HubConnection },
      ],
    });
    const service = TestBed.inject(TrackingService);

    const connecting = service.connect();
    await service.disconnect();
    resolveStart();
    await connecting;

    expect(service.state()).toBe('disconnected');
  });

  it('CA7_avisa_cuando_SignalR_se_reconecta_solo', async () => {
    const connection = fakeConnection();
    TestBed.configureTestingModule({
      providers: [
        { provide: HUB_CONNECTION_FACTORY, useValue: () => connection as unknown as HubConnection },
      ],
    });
    const service = TestBed.inject(TrackingService);
    let reconnections = 0;
    service.reconnected$.subscribe(() => reconnections++);

    await service.connect();
    connection.callbacks['reconnecting']();
    connection.callbacks['reconnected']();

    expect(reconnections).toBe(1);
  });

  it('CA7_una_conexion_abandonada_no_reenvia_posiciones', async () => {
    const handlers: ((p: TripPosition) => void)[] = [];
    const connection = {
      ...fakeConnection(),
      on: vi.fn((_: string, h: (p: TripPosition) => void) => handlers.push(h)),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: HUB_CONNECTION_FACTORY, useValue: () => connection as unknown as HubConnection },
      ],
    });
    const service = TestBed.inject(TrackingService);
    const received: TripPosition[] = [];
    service.positions$.subscribe((p) => received.push(p));

    await service.connect();
    await service.disconnect();
    handlers[0]({ tripId: 't1' } as TripPosition);

    expect(received).toEqual([]);
  });
});
