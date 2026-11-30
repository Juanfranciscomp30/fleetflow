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
    };
    TestBed.configureTestingModule({
      providers: [{ provide: HUB_CONNECTION_FACTORY, useValue: () => connection as unknown as HubConnection }],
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
});
