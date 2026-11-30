import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ToastService {
  success(_message: string): void {}
  error(_message: string): void {}
}
