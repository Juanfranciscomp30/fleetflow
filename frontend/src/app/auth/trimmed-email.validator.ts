import { AbstractControl, ValidationErrors, Validators } from '@angular/forms';

/** Como Validators.email, pero ignora los espacios de los extremos (pegar o autocompletar); el valor se recorta al enviar. */
export function trimmedEmail(control: AbstractControl<string>): ValidationErrors | null {
  const value = (control.value ?? '').trim();
  return value === '' ? null : Validators.email({ value } as AbstractControl);
}
