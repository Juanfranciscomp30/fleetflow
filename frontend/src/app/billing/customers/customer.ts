/** Tarifa de un cliente (TariffDto, spec 004). */
export interface Tariff {
  description: string;
  routeId: string | null;
  monthlyFee: number;
  pricePerPassenger: number;
  passengers: number;
}

/** Cliente al que factura la empresa (CustomerDto, spec 004). */
export interface Customer {
  id: string;
  name: string;
  taxId: string | null;
  email: string;
  address: string | null;
  tariffs: Tariff[];
}

/** Cuerpo de POST/PUT /api/billing/customers. Las tarifas se reemplazan enteras. */
export type SaveCustomer = Omit<Customer, 'id'>;
