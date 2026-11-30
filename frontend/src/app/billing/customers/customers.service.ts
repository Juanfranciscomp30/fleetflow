import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Customer, SaveCustomer } from './customer';

@Injectable({ providedIn: 'root' })
export class CustomersService {
  list(): Observable<Customer[]> { throw new Error('Sin implementar'); }
  create(_c: SaveCustomer): Observable<Customer> { throw new Error('Sin implementar'); }
  update(_id: string, _c: SaveCustomer): Observable<Customer> { throw new Error('Sin implementar'); }
}
