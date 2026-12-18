import { Component, inject, ViewContainerRef, DestroyRef, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatMenuModule } from '@angular/material/menu';
import { debounceTime } from 'rxjs';
import { ProductsStore, isLow } from './products.store';
import { maxStock, units } from './validation';
import { ProductDialog, Action } from './product-dialog';
import { Product } from './product';

@Component({
  selector: 'app-inventory',
  imports: [MatButton, ReactiveFormsModule, MatMenuModule],
  providers: [ProductsStore],
  templateUrl: './inventory.html',
  styleUrl: './inventory.scss',
})
export class Inventory {
  readonly store = inject(ProductsStore);
  readonly low = isLow;
  readonly actions: Action[] = [
    'Product details',
    'Edit product',
    'Add Stock',
    'Remove Stock',
    'Delete product',
  ];
  readonly filtered = signal(false);
  readonly filters = inject(FormBuilder).nonNullable.group(
    { name: '', min: ['', units(0)], max: ['', units(0)] },
    {
      validators: (group) => {
        const { min, max } = group.value;
        return min && max && +min > +max ? { order: true } : null;
      },
    },
  );
  private readonly dialogs = inject(MatDialog);
  private readonly viewContainerRef = inject(ViewContainerRef);
  private readonly notices = inject(MatSnackBar);
  private readonly destroy = inject(DestroyRef);
  constructor() {
    this.apply();
    this.filters.valueChanges
      .pipe(debounceTime(300), takeUntilDestroyed())
      .subscribe(() => this.apply());
  }
  apply() {
    if (this.filters.invalid) return;
    const { name, min, max } = this.filters.getRawValue();
    this.filtered.set(!!(name.trim() || min || max));
    this.store.setFilters(
      name.trim(),
      min || max ? { min: +min, max: max ? +max : maxStock } : undefined,
    );
  }
  open(action: Action, product?: Product, trigger?: HTMLButtonElement) {
    const ref = this.dialogs.open(ProductDialog, {
      viewContainerRef: this.viewContainerRef,
      data: { action, product },
      width: '480px',
      maxWidth: '94vw',
      autoFocus: 'first-heading',
      restoreFocus: false,
    });
    ref
      .afterClosed()
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe((message) => {
        if (message) this.notices.open(message, 'Dismiss', { duration: 5000 });
        const root: HTMLElement = this.viewContainerRef.element.nativeElement;
        (
          (trigger?.isConnected ? trigger : null) ??
          root.querySelector<HTMLElement>('#action-' + product?.id) ??
          root.querySelector<HTMLElement>(product ? 'h1' : '#new')
        )?.focus();
      });
  }
}
