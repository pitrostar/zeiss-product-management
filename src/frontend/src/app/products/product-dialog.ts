import { Component, DestroyRef, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButton } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { Observable } from 'rxjs';
import { ProblemDetails, Product } from './product';
import { ProductApiService, exactPrice } from './product-api.service';
import { ProductsStore } from './products.store';
import { maxStock, trimmed, units } from './validation';

export type Action =
  | 'New Product'
  | 'Product details'
  | 'Edit product'
  | 'Add Stock'
  | 'Remove Stock'
  | 'Delete product';
@Component({
  selector: 'app-product-dialog',
  imports: [DatePipe, MatDialogModule, MatButton, MatInputModule, ReactiveFormsModule],
  templateUrl: './product-dialog.html',
  styles: `
    mat-form-field {
      display: block;
      margin-top: 12px;
    }
    p,
    div {
      overflow-wrap: anywhere;
    }
    .snapshot {
      background: #edf4fc;
      color: #16375c;
      border-radius: 10px;
      padding: 12px;
      white-space: pre-wrap;
    }
  `,
})
export class ProductDialog {
  readonly limit = maxStock;
  readonly data = inject<{ action: Action; product?: Product }>(MAT_DIALOG_DATA);
  readonly action = this.data.action;
  readonly creating = this.action === 'New Product';
  readonly editing = this.action === 'Edit product';
  readonly details = this.action === 'Product details';
  readonly deleting = this.action === 'Delete product';
  readonly adding = this.action === 'Add Stock';
  readonly adjusting = this.adding || this.action === 'Remove Stock';
  readonly store = inject(ProductsStore);
  private readonly api = inject(ProductApiService);
  private readonly ref = inject(MatDialogRef<ProductDialog>);
  private readonly confirmed = signal(false);
  private readonly destroy = inject(DestroyRef);
  readonly current = signal<Product | null>(null);
  readonly loading = signal(false);
  readonly message = signal('');
  readonly reloadRequired = signal(false);
  readonly missing = signal(false);
  readonly comparing = signal(false);
  readonly reviewed = signal(false);
  readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', trimmed(150, true)],
    description: ['', trimmed(1000)],
    price: ['', [Validators.required, Validators.pattern(exactPrice)]],
    stock: ['', [Validators.required, units(0)]],
    quantity: ['', [Validators.required, units(1)]],
  });
  readonly fields = this.form.controls;

  constructor() {
    if (!this.creating) this.fields.stock.disable();
    if (!this.adjusting) this.fields.quantity.disable();
    if (!this.creating && !this.editing) {
      this.fields.name.disable();
      this.fields.description.disable();
      this.fields.price.disable();
    }
    if (!this.creating) this.reload();
  }
  reload() {
    if (this.loading()) return;
    this.loading.set(true);
    this.api
      .get(this.data.product!.id)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (p) => {
          if (this.editing) {
            if (!this.current())
              this.form.patchValue({
                name: p.name,
                description: p.description ?? '',
                price: p.price,
              });
            else {
              this.comparing.set(true);
              this.reviewed.set(false);
            }
          }
          this.current.set(p);
          this.loading.set(false);
          this.message.set('');
          this.reloadRequired.set(false);
        },
        error: (e: ProblemDetails) => {
          this.loading.set(false);
          this.reloadRequired.set(true);
          this.fail(e, false);
        },
      });
  }
  get balance() {
    return (this.current()?.stock ?? 0) + (this.adding ? 1 : -1) * +this.fields.quantity.value;
  }
  get blocked() {
    return (
      this.confirmed() ||
      this.loading() ||
      this.store.mutating() ||
      this.reloadRequired() ||
      this.missing() ||
      (!this.creating && !this.current()) ||
      (this.comparing() && !this.reviewed()) ||
      (this.adjusting && (this.balance < 0 || this.balance > maxStock))
    );
  }
  submit() {
    if (this.details || this.blocked) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const { name, description, price, stock, quantity } = this.form.getRawValue();
    const draft = { name: name.trim(), description: description.trim() || null, price };
    const p = this.current();
    let result: Observable<unknown>;
    if (!p) result = this.store.create({ ...draft, stock: +stock });
    else if (this.editing) result = this.store.update(p.id, { ...draft, version: p.version });
    else if (this.deleting) result = this.store.delete(p.id);
    else
      result = this.adding
        ? this.store.addToStock(p.id, +quantity)
        : this.store.decrementStock(p.id, +quantity);
    this.message.set('');
    this.ref.disableClose = true;
    result.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: (value) => {
        this.confirmed.set(true);
        this.ref.close(
          this.adjusting
            ? 'Stock updated. Current balance: ' + (value as Product).stock + '.'
            : this.deleting
              ? 'Product deleted.'
              : this.editing
                ? 'Product updated.'
                : 'Product created.',
        );
      },
      error: (e: ProblemDetails) => {
        this.ref.disableClose = false;
        this.fail(e, true);
      },
    });
  }
  private fail(e: ProblemDetails, write: boolean) {
    let message = e.detail || e.title;
    if (e.code === 'product_not_found' || e.status === 404) {
      this.missing.set(true);
      message = 'This product no longer exists.';
      this.store.refresh();
    } else if (write && this.editing && (e.code === 'concurrency_conflict' || e.status === 409)) {
      message =
        'Another user changed this product. Reload and compare with your draft before saving.';
      this.reloadRequired.set(true);
    } else if (write && this.adjusting) {
      if (e.code === 'insufficient_stock' || e.code === 'stock_overflow') {
        message =
          e.code === 'insufficient_stock'
            ? 'Insufficient stock. Reload the current balance.'
            : 'Stock limit exceeded. Reload the current balance.';
        this.reloadRequired.set(true);
      } else if (!e.status || e.status >= 500 || e.status === 408) {
        message =
          'Outcome uncertain. Reload and check the balance before adjusting again. Do not repeat the change blindly.';
        this.reloadRequired.set(true);
      }
    }
    for (const [key, errors] of Object.entries(e.errors ?? {})) {
      const control = this.form.get(key.split('.').pop()!.toLowerCase());
      if (write && control?.enabled) control.setErrors({ server: errors.join(' ') });
      else message += ' ' + errors.join(' ');
    }
    this.message.set(message + (e.traceId ? ' Trace ID: ' + e.traceId : ''));
  }
}
