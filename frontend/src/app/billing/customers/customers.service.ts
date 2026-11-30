import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Customer, SaveCustomer } from './customer';

/** Cliente HTTP de /api/billing/customers (spec 004, pantalla en la spec 018). */
@Injectable({ providedIn: 'root' })
export class CustomersService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/billing/customers';

  list(): Observable<Customer[]> {
    return this.http.get<Customer[]>(this.url);
  }

  create(customer: SaveCustomer): Observable<Customer> {
    return this.http.post<Customer>(this.url, customer);
  }

  /** Reemplaza los datos y todas las tarifas del cliente. */
  update(id: string, customer: SaveCustomer): Observable<Customer> {
    return this.http.put<Customer>(`${this.url}/${id}`, customer);
  }
}
