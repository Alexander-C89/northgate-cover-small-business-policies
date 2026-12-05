import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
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

      <form [formGroup]="form" (ngSubmit)="create()" (input)="clearQuote()" (change)="clearQuote()">
        <label>
          Business name
          <input formControlName="businessName" />
          @if (form.controls.businessName.touched && form.controls.businessName.hasError('required')) {
            <small class="field-error">Enter a business name.</small>
          }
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
          @if (form.controls.insuredValue.touched && form.controls.insuredValue.invalid) {
            <small class="field-error">Enter an amount between EUR 10,000 and EUR 2,000,000.</small>
          }
        </label>
        <label>
          Start date
          <input type="date" formControlName="startDate" [min]="today" [max]="latestStartDate" />
          <small class="muted">Choose a date between {{ today }} and {{ latestStartDate }} (UTC).</small>
          @if (form.controls.startDate.touched && form.controls.startDate.hasError('required')) {
            <small class="field-error">Choose a start date.</small>
          }
          @if (form.controls.startDate.touched && form.controls.startDate.hasError('startDateRange')) {
            <small class="field-error">The start date must be today or within the next 60 days.</small>
          }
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
    .field-error { color: #8b1e1e; }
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
  readonly today = this.todayIso();
  readonly latestStartDate = this.addDays(this.today, 60);
  busy = false;
  error: ApiError | null = null;
  quote: Quote | null = null;

  private readonly startDateRangeValidator: ValidatorFn = (control) => {
    const value = control.value as string;
    if (!value) {
      return null;
    }
    return value >= this.today && value <= this.latestStartDate ? null : { startDateRange: true };
  };

  form = this.fb.nonNullable.group({
    businessName: ['', Validators.required],
    businessType: this.fb.nonNullable.control<BusinessType>('Office', Validators.required),
    insuredValue: [100000, [Validators.required, Validators.min(10000), Validators.max(2000000)]],
    startDate: [this.today, [Validators.required, this.startDateRangeValidator]]
  });

  create(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy = true;
    this.error = null;
    this.quote = null;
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

  clearQuote(): void {
    this.quote = null;
    this.error = null;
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

  private addDays(date: string, days: number): string {
    const result = new Date(`${date}T00:00:00.000Z`);
    result.setUTCDate(result.getUTCDate() + days);
    return result.toISOString().slice(0, 10);
  }
}
