/** Tipos y estados tal como los envía la API (enums serializados por nombre, spec 022). */
export type VehicleDocumentType = 'Itv' | 'Insurance' | 'Tachograph';
export type DriverDocumentType = 'DrivingLicence' | 'Cap' | 'TachographCard' | 'MedicalCheck';
export type ComplianceDocumentType = VehicleDocumentType | DriverDocumentType;
export type ComplianceStatus = 'Expired' | 'Expiring' | 'Ok';

export const DOCUMENT_TYPES: Record<ComplianceDocumentType, string> = {
  Itv: 'ITV',
  Insurance: 'Seguro',
  Tachograph: 'Tacógrafo',
  DrivingLicence: 'Carnet de conducir',
  Cap: 'CAP',
  TachographCard: 'Tarjeta de tacógrafo',
  MedicalCheck: 'Reconocimiento médico',
};

export const VEHICLE_DOCUMENT_TYPES: VehicleDocumentType[] = ['Itv', 'Insurance', 'Tachograph'];

/** Documento tal como lo devuelve la API (ComplianceDocumentDto). */
export interface ComplianceDocument {
  id: string;
  type: ComplianceDocumentType;
  vehicleId: string | null;
  vehiclePlate: string | null;
  driverUserId: string | null;
  reference: string | null;
  /** Fecha ISO sin hora: "2027-01-10". */
  expiresOn: string;
  status: ComplianceStatus;
  daysLeft: number;
}

/** Cuerpo de alta y edición (SaveComplianceDocumentRequest). */
export interface SaveComplianceDocument {
  type: ComplianceDocumentType;
  vehicleId: string | null;
  driverUserId: string | null;
  reference: string | null;
  expiresOn: string;
}

export interface DocumentFilter {
  status?: ComplianceStatus;
  vehicleId?: string;
}
