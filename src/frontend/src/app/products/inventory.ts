import { Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { ProductsStore } from './products.store';

@Component({
  selector: 'app-inventory',
  imports: [MatButton],
  providers: [ProductsStore],
  templateUrl: './inventory.html',
  styleUrl: './inventory.scss',
})
export class Inventory {
  protected readonly store = inject(ProductsStore);
  constructor() {
    this.store.refresh();
  }
}
