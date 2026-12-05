/** Tipos y estados tal como los envía la API (enums serializados por nombre, spec 005). */
export type IncidentType = 'Breakdown' | 'Delay' | 'Accident' | 'Passenger';
export type IncidentStatus = 'Open' | 'InProgress' | 'Resolved' | 'Closed';

export const INCIDENT_TYPES: Record<IncidentType, string> = {
  Breakdown: 'Avería',
  Delay: 'Retraso',
  Accident: 'Accidente',
  Passenger: 'Pasajero',
};

export const INCIDENT_STATUSES: Record<IncidentStatus, string> = {
  Open: 'Abierta',
  InProgress: 'En curso',
  Resolved: 'Resuelta',
  Closed: 'Cerrada',
};

/** Fila del listado (IncidentSummaryDto). */
export interface IncidentSummary {
  id: string;
  type: IncidentType;
  title: string;
  status: IncidentStatus;
  vehicleId: string | null;
  routeId: string | null;
  reportedBy: string;
  reportedAt: string;
}

export interface IncidentStatusChange {
  from: IncidentStatus;
  to: IncidentStatus;
  comment: string | null;
  changedBy: string;
  changedAt: string;
}

/** Detalle (IncidentDto) con historial y transiciones permitidas desde el estado actual. */
export interface Incident extends IncidentSummary {
  description: string | null;
  history: IncidentStatusChange[];
  allowedTransitions: IncidentStatus[];
}

/** Cuerpo de POST /api/incidents. Sin tenantId: el backend lo saca del JWT. */
export interface ReportIncident {
  type: IncidentType;
  title: string;
  description: string | null;
  vehicleId: string | null;
  routeId: string | null;
}

/** Cuerpo de POST /api/incidents/{id}/family-notice (spec 025). */
export interface FamilyNotice {
  message: string;
  delayMinutes: number | null;
}

/** Respuesta 202 del aviso: cuántas familias lo van a recibir. */
export interface FamilyNoticeSent {
  recipients: number;
}
