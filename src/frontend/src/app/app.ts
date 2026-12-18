import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `<header>Product management</header>
    <main><router-outlet /></main>`,
  styles: `
    header {
      background: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
      padding: 1rem max(5%, (100% - 60rem)/2);
      font-weight: 600;
    }
    main {
      width: min(90%, 60rem);
      margin: 2rem auto;
    }
  `,
})
export class App {}
