import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal, WritableSignal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { catchError, Observable, of } from 'rxjs';
import {
  formatEuros,
  InvoiceSummary,
  label,
  MONTHS,
  previousMonthInMadrid,
} from '../billing/invoices/invoice';
import { InvoicesService } from '../billing/invoices/invoices.service';
import { Icon } from '../design/icon';
import { ComplianceDocument } from '../fleet/documents/compliance-document';
import { ComplianceDocumentsService } from '../fleet/documents/compliance-documents.service';
import { Vehicle } from '../fleet/vehicles/vehicle';
import { VehiclesService } from '../fleet/vehicles/vehicles.service';
import { INCIDENT_STATUSES, IncidentSummary } from '../incidents/incident';
import { IncidentsService } from '../incidents/incidents.service';
import { RouteSummary } from '../routes/live-map/tracking.models';
import { ActiveTrip } from './active-trip';
import { HomeService } from './home.service';

/** undefined = cargando; null = la fuente falló (spec 017, CA-3). */
type Source<T> = T[] | null | undefined;

/** Panel de inicio de la oficina (spec 017): indicadores del día, viajes en curso e incidencias por atender. */
@Component({
  selector: 'app-home-page',
  imports: [DatePipe, RouterLink, Icon],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage implements OnInit {
  private readonly vehiclesService = inject(VehiclesService);
  private readonly homeService = inject(HomeService);
  private readonly incidentsService = inject(IncidentsService);
  private readonly invoicesService = inject(InvoicesService);
  private readonly documentsService = inject(ComplianceDocumentsService);

  protected readonly statusLabel = INCIDENT_STATUSES;
  protected readonly vehicles = signal<Source<Vehicle>>(undefined);
  protected readonly trips = signal<Source<ActiveTrip>>(undefined);
  protected readonly incidents = signal<Source<IncidentSummary>>(undefined);
  protected readonly invoices = signal<Source<InvoiceSummary>>(undefined);
  protected readonly documents = signal<Source<ComplianceDocument>>(undefined);
  protected readonly routes = signal<Source<RouteSummary>>(undefined);
  /** Spec 026: rutas cuyo vehículo no tiene plazas de silla suficientes. */
  protected readonly withoutAdaptedSpace = computed(() =>
    (this.routes() ?? []).filter((r) => r.accessibilityWarning),
  );

  private readonly now = new Date();
  protected readonly period = previousMonthInMadrid(this.now);
  protected readonly periodLabel = label(this.period);
  /** Saludo y fecha en hora de Madrid, igual que el periodo de facturación. */
  private readonly madrid = madridClock(this.now);
  protected readonly greeting = greetingFor(this.madrid.hour);
  protected readonly today = `${capitalize(this.madrid.weekday)}, ${this.madrid.day} de ${MONTHS[this.madrid.month - 1]}`;

  protected readonly seats = computed(() => sum(this.vehicles(), (v) => v.seats));
  protected readonly onBoard = computed(() => sum(this.trips(), (t) => t.passengersOnBoard));
  protected readonly openCount = computed(() =>
    count(this.incidents(), (i) => i.status === 'Open'),
  );
  protected readonly inProgressCount = computed(() =>
    count(this.incidents(), (i) => i.status === 'InProgress'),
  );
  /** Documentos caducados o que caducan en 30 días o menos (spec 022, CA-8). */
  protected readonly toRenew = computed(() =>
    count(this.documents(), (d) => d.status === 'Expired' || d.status === 'Expiring'),
  );
  protected readonly billed = computed(() => sum(this.invoices(), (i) => i.total));
  /** Abiertas o en curso, más recientes primero, como mucho 5 (CA-5). */
  protected readonly pending = computed(() =>
    (this.incidents() ?? [])
      .filter((i) => i.status === 'Open' || i.status === 'InProgress')
      .sort((a, b) => b.reportedAt.localeCompare(a.reportedAt))
      .slice(0, 5),
  );

  ngOnInit(): void {
    this.load(this.vehiclesService.list(), this.vehicles);
    this.load(this.homeService.activeTrips(), this.trips);
    this.load(this.incidentsService.list(), this.incidents);
    this.load(this.invoicesService.list(this.period), this.invoices);
    this.load(this.documentsService.list(), this.documents);
    this.load(this.homeService.routes(), this.routes);
  }

  /** Valor de un indicador: "…" cargando, "—" si su fuente falló. */
  protected show(source: Source<unknown>, value: string | number): string {
    return source === undefined ? '…' : source === null ? '—' : String(value);
  }

  protected money(amount: number): string {
    return `${formatEuros(amount)} €`;
  }

  protected plural(n: number, one: string, many: string): string {
    return `${n} ${n === 1 ? one : many}`;
  }

  private load<T>(request: Observable<T[]>, target: WritableSignal<Source<T>>): void {
    request.pipe(catchError(() => of(null))).subscribe((value) => target.set(value));
  }
}

function sum<T>(items: Source<T>, pick: (item: T) => number): number {
  return (items ?? []).reduce((total, item) => total + pick(item), 0);
}

function count<T>(items: Source<T>, test: (item: T) => boolean): number {
  return (items ?? []).filter(test).length;
}

function madridClock(now: Date): { hour: number; weekday: string; day: number; month: number } {
  const parts = new Intl.DateTimeFormat('es-ES', {
    timeZone: 'Europe/Madrid',
    hour: 'numeric',
    hourCycle: 'h23',
    weekday: 'long',
    day: 'numeric',
    month: 'numeric',
  }).formatToParts(now);
  const part = (type: Intl.DateTimeFormatPartTypes) =>
    parts.find((p) => p.type === type)?.value ?? '';
  return {
    hour: Number(part('hour')),
    weekday: part('weekday'),
    day: Number(part('day')),
    month: Number(part('month')),
  };
}

function greetingFor(hour: number): string {
  return hour < 14 ? 'Buenos días' : hour < 21 ? 'Buenas tardes' : 'Buenas noches';
}

function capitalize(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}
