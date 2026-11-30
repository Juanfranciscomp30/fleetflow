/** Datos fiscales de la empresa que emite las facturas (BillingProfileDto, spec 004). */
export interface BillingProfile {
  legalName: string;
  taxId: string;
  address: string;
  email: string | null;
}
