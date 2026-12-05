import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ErrorBannerComponent } from '../core/error-banner.component';
import { ApiError, PolicyDetail } from '../core/models';

@Component({
  selector: 'app-policy-detail-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, ErrorBannerComponent, CurrencyPipe, DatePipe],
  template: `
    @if (policy) {
      <section class="card">
        <p><a routerLink="/policies">← Back to search</a></p>
        <h1>{{ policy.policyNumber }}</h1>
        <p>{{ policy.businessName }} · {{ policy.businessType }} · <strong>{{ policy.status }}</strong></p>
        <p>
          Term {{ policy.termStartDate }} → {{ policy.termEndDate }} ·
          Insured {{ policy.currentInsuredValue | currency:'EUR':'symbol':'1.2-2' }} ·
          Premium in force <strong>{{ policy.premiumInForce | currency:'EUR':'symbol':'1.2-2' }}</strong>
        </p>

        <app-error-banner [error]="error" />
        @if (successMessage) {
          <div class="success" role="status" aria-live="polite">
            <strong>{{ successMessage }}</strong>
            @if (successMovementAmount !== null) {
              <span>{{ successMovementLabel }}: {{ successMovementAmount | currency:'EUR':'symbol':'1.2-2' }}</span>
            }
          </div>
        }

        <h2>Versions</h2>
        <table>
          <thead>
            <tr>
              <th>#</th><th>Effective</th><th>Insured</th><th>Annual premium</th><th>Reason</th><th>By</th>
            </tr>
          </thead>
          <tbody>
            @for (v of policy.versions; track v.versionNumber) {
              <tr>
                <td>{{ v.versionNumber }}</td>
                <td>{{ v.effectiveDate }}</td>
                <td>{{ v.insuredValue | currency:'EUR':'symbol':'1.2-2' }}</td>
                <td>{{ v.annualPremium | currency:'EUR':'symbol':'1.2-2' }}</td>
                <td>{{ v.reason }}</td>
                <td>{{ v.createdBy }}</td>
              </tr>
            }
          </tbody>
        </table>

        <h2>Premium movements</h2>
        <table>
          <thead>
            <tr>
              <th>Type</th><th>Effective</th><th>Amount</th><th>Reason</th><th>When</th><th>By</th>
            </tr>
          </thead>
          <tbody>
            @for (m of policy.premiumMovements; track m.createdAtUtc + m.type) {
              <tr>
                <td>{{ m.type }}</td>
                <td>{{ m.effectiveDate }}</td>
                <td>{{ m.amount | currency:'EUR':'symbol':'1.2-2' }}</td>
                <td>{{ m.reason }}</td>
                <td>{{ m.createdAtUtc | date:'medium' }}</td>
                <td>{{ m.createdBy }}</td>
              </tr>
            }
          </tbody>
        </table>

        @if (policy.status === 'Active') {
          <div class="actions">
            <form class="subcard" [formGroup]="endorseForm" (ngSubmit)="endorse()">
              <h3>Endorse (change insured value)</h3>
              <label>New insured value <input type="number" formControlName="insuredValue" /></label>
              <label>Effective date <input type="date" formControlName="effectiveDate" /></label>
              <label>Reason <input formControlName="reason" /></label>
              <button type="submit" [disabled]="endorseForm.invalid || busy">Apply endorsement</button>
            </form>

            <form class="subcard" [formGroup]="cancelForm" (ngSubmit)="cancel()">
              <h3>Cancel policy</h3>
              <label>Effective date <input type="date" formControlName="effectiveDate" /></label>
              <label>Reason <input formControlName="reason" /></label>
              <button type="submit" class="danger" [disabled]="cancelForm.invalid || busy">Cancel policy</button>
            </form>
          </div>
        }
      </section>
    } @else if (!error) {
      <p class="muted">Loading…</p>
    } @else {
      <app-error-banner [error]="error" />
    }
  `,
  styles: [`
    .actions { display: grid; gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); margin-top: 1.5rem; }
    .subcard { background: #f7f4ef; padding: 1rem; border-radius: 8px; }
    .danger { background: #8b1e1e; color: #fff; }
    .success { display: grid; gap: 0.25rem; margin: 1rem 0; padding: 0.75rem 1rem; background: #e4efe8; border-left: 3px solid #1f4d3a; }
  `]
})
export class PolicyDetailPageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);

  policy: PolicyDetail | null = null;
  error: ApiError | null = null;
  busy = false;
  successMessage: string | null = null;
  successMovementLabel = '';
  successMovementAmount: number | null = null;

  endorseForm = this.fb.nonNullable.group({
    insuredValue: [150000, [Validators.required, Validators.min(10000)]],
    effectiveDate: [this.todayIso(), Validators.required],
    reason: ['Coverage change', Validators.required]
  });

  cancelForm = this.fb.nonNullable.group({
    effectiveDate: [this.todayIso(), Validators.required],
    reason: ['Cancellation requested', Validators.required]
  });

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.load(id);
    }
  }

  endorse(): void {
    if (!this.policy || this.endorseForm.invalid) {
      return;
    }
    this.busy = true;
    this.error = null;
    this.clearSuccess();
    this.api.endorse(this.policy.id, this.endorseForm.getRawValue()).subscribe({
      next: (p) => {
        this.policy = p;
        const movement = [...p.premiumMovements].reverse().find((item) => item.type === 'Endorsement');
        this.successMessage = 'Endorsement applied.';
        this.successMovementLabel = 'Premium adjustment';
        this.successMovementAmount = movement?.amount ?? null;
        this.busy = false;
      },
      error: (e: ApiError) => {
        this.error = e;
        this.busy = false;
      }
    });
  }

  cancel(): void {
    if (!this.policy || this.cancelForm.invalid) {
      return;
    }
    if (!globalThis.confirm(`Cancel policy ${this.policy.policyNumber}? A prorated refund will be recorded.`)) {
      return;
    }
    this.busy = true;
    this.error = null;
    this.clearSuccess();
    this.api.cancel(this.policy.id, this.cancelForm.getRawValue()).subscribe({
      next: (p) => {
        this.policy = p;
        const movement = [...p.premiumMovements].reverse().find((item) => item.type === 'Cancellation');
        this.successMessage = 'Policy cancelled.';
        this.successMovementLabel = 'Refund recorded';
        this.successMovementAmount = movement?.amount ?? null;
        this.busy = false;
      },
      error: (e: ApiError) => {
        this.error = e;
        this.busy = false;
      }
    });
  }

  private load(id: string): void {
    this.api.getPolicy(id).subscribe({
      next: (p) => (this.policy = p),
      error: (e: ApiError) => (this.error = e)
    });
  }

  private todayIso(): string {
    return new Date().toISOString().slice(0, 10);
  }

  private clearSuccess(): void {
    this.successMessage = null;
    this.successMovementAmount = null;
  }
}
