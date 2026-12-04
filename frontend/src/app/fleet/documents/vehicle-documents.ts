import { Component, input } from '@angular/core';
import { Vehicle } from '../vehicles/vehicle';

/** Ficha de documentos de un vehículo con su semáforo de caducidad (spec 022, CA-8). */
@Component({
  selector: 'app-vehicle-documents',
  template: '',
})
export class VehicleDocuments {
  readonly vehicle = input.required<Vehicle>();
}
