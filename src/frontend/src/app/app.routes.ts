import { Routes } from '@angular/router';
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'products' },
  {
    path: 'products',
    title: 'Product inventory',
    loadComponent: () => import('./products/inventory').then((m) => m.Inventory),
  },
];
