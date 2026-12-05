import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ErrorBannerComponent } from '../core/error-banner.component';
import { ApiError, BusinessType, Quote } from '../core/models';

@Component({
  selector: 'app-quote-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, ErrorBannerComponent, CurrencyPipe, DatePipe],
  template: `
    <section class="card">
      <h1>New quote</h1>
      <p class="muted">Create a priced offer for a small-business policy.</p>

      <form [formGroup]="form" (ngSubmit)="create()">
        <label>
          Business name
          <input formControlName="businessName" />
        </label>
        <label>
          Business type
          <select formControlName="businessType">
            @for (t of businessTypes; track t) {
              <option [value]="t">{{ t }}</option>
            }
          </select>
        </label>
        <label>
          Insured value (EUR)
          <input type="number" formControlName="insuredValue" min="10000" max="2000000" step="0.01" />
        </label>
        <label>
          Start date
          <input type="date" formControlName="startDate" />
        </label>
        <button type="submit" [disabled]="form.invalid || busy">Calculate quote</button>
      </form>

      <app-error-banner [error]="error" />

      @if (quote) {
        <div class="result">
          <h2>{{ quote.quoteNumber }}</h2>
          <p>
            Annual premium:
            <strong>{{ quote.annualPremium | currency:'EUR':'symbol':'1.2-2' }}</strong>
          </p>
          <p>Status: <strong>{{ quote.status }}</strong></p>
          <p class="muted">Valid until {{ quote.validUntilUtc | date:'medium' }}</p>

          @if (quote.requiresReview && quote.status === 'PendingReview') {
            <div class="review">
              <strong>Review required before issue</strong>
              <p>{{ quote.reviewNote }}</p>
              <button type="button" (click)="approve()" [disabled]="busy">Approve quote</button>
            </div>
          }

          @if (quote.status === 'Draft' || quote.status === 'Approved') {
            <button type="button" class="primary" (click)="issue()" [disabled]="busy">Issue policy</button>
          }

          @if (quote.issuedPolicyId) {
            <p>
              Policy issued —
              <a [routerLink]="['/policies', quote.issuedPolicyId]">Open policy</a>
            </p>
          }
        </div>
      }
    </section>
  `,
  styles: [`
    .result { margin-top: 1.25rem; padding-top: 1rem; border-top: 1px solid #d7d2c8; }
    .review {
      background: #fff6e5;
      border: 1px solid #c27c14;
      padding: 0.75rem 1rem;
      border-radius: 6px;
      margin: 0.75rem 0;
    }
  `]
})
export class QuotePageComponent {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);

  readonly businessTypes: BusinessType[] = ['Office', 'RetailShop', 'Restaurant', 'Workshop'];
  busy = false;
  error: ApiError | null = null;
  quote: Quote | null = null;

  form = this.fb.nonNullable.group({
    businessName: ['', Validators.required],
    businessType: this.fb.nonNullable.control<BusinessType>('Office', Validators.required),
    insuredValue: [100000, [Validators.required, Validators.min(10000), Validators.max(2000000)]],
    startDate: [this.todayIso(), Validators.required]
  });

  create(): void {
    if (this.form.invalid) {
      return;
    }
    this.busy = true;
    this.error = null;
    const v = this.form.getRawValue();
    this.api.createQuote(v).subscribe({
      next: (q) => {
        this.quote = q;
        this.busy = false;
      },
      error: (e: ApiError) => {
        this.error = e;
        this.busy = false;
      }
    });
  }

  approve(): void {
    if (!this.quote) {
      return;
    }
    this.busy = true;
    this.error = null;
    this.api.approveQuote(this.quote.id, 'Manual review approved').subscribe({
      next: (q) => {
        this.quote = q;
        this.busy = false;
      },
      error: (e: ApiError) => {
        this.error = e;
        this.busy = false;
      }
    });
  }

  issue(): void {
    if (!this.quote) {
      return;
    }
    this.busy = true;
    this.error = null;
    this.api.issueQuote(this.quote.id).subscribe({
      next: (policy) => {
        this.busy = false;
        void this.router.navigate(['/policies', policy.id]);
      },
      error: (e: ApiError) => {
        this.error = e;
        this.busy = false;
      }
    });
  }

  private todayIso(): string {
    return new Date().toISOString().slice(0, 10);
  }
}
