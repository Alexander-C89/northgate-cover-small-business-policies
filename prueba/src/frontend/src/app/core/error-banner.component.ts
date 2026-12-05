import { Component, Input } from '@angular/core';
import { ApiError } from './models';

@Component({
  selector: 'app-error-banner',
  standalone: true,
  template: `
    @if (error) {
      <div class="error" role="alert">
        <strong>{{ error.code }}</strong> — {{ error.message }}
        @if (error.details.length) {
          <ul>
            @for (d of error.details; track d.message) {
              <li>{{ d.field ? d.field + ': ' : '' }}{{ d.message }}</li>
            }
          </ul>
        }
      </div>
    }
  `,
  styles: [`
    .error {
      background: #fde8e8;
      border: 1px solid #c62828;
      color: #7f1d1d;
      padding: 0.75rem 1rem;
      border-radius: 6px;
      margin: 0.75rem 0;
    }
    ul { margin: 0.5rem 0 0; padding-left: 1.2rem; }
  `]
})
export class ErrorBannerComponent {
  @Input() error: ApiError | null = null;
}
