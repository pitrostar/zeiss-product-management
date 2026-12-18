import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `<header>Product management</header>
    <main><router-outlet /></main>`,
  styles: `
    header {
      background: #103766;
      color: var(--mat-sys-on-primary);
      padding: 1rem max(4%, (100% - 72rem)/2);
      font-weight: 600;
    }
    main {
      width: min(92%, 72rem);
      margin: 2rem auto;
    }
  `,
})
export class App {}
