import { ValidatorFn } from '@angular/forms';
export const maxStock = 2147483647;
export function units(min: number): ValidatorFn {
  return ({ value }) =>
    !value || (/^\d+$/.test(value) && +value >= min && +value <= maxStock) ? null : { units: true };
}
export function trimmed(max: number, required = false): ValidatorFn {
  return ({ value }) =>
    value.trim().length > max || (required && !value.trim()) ? { length: true } : null;
}
