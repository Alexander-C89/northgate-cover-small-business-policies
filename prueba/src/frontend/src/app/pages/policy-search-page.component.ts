import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ErrorBannerComponent } from '../core/error-banner.component';
import { ApiError, PolicyDisplayStatus, PolicySummary } from '../core/models';

@Component({
  selector: 'app-policy-search-page',
  standalone: true,
  imports: [FormsModule, RouterLink, ErrorBannerComponent, CurrencyPipe],
  template: `
    <section class="card">
      <h1>Search policies</h1>
      <div class="filters">
        <input [(ngModel)]="q" placeholder="Policy number or business name" (keyup.enter)="search(1)" />
        <select [(ngModel)]="status">
          <option value="">All statuses</option>
          <option value="Active">Active</option>
          <option value="Cancelled">Cancelled</option>
          <option value="Expired">Expired</option>
        </select>
        <button type="button" (click)="search(1)" [disabled]="loading">Search</button>
      </div>

      <app-error-banner [error]="error" />
      @if (loading) {
        <p class="muted" role="status" aria-live="polite">Searching policies…</p>
      }

      <table>
        <thead>
          <tr>
            <th>Number</th>
            <th>Business</th>
            <th>Status</th>
            <th>Premium in force</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @for (p of items; track p.id) {
            <tr>
              <td>{{ p.policyNumber }}</td>
              <td>{{ p.businessName }}</td>
              <td>{{ p.status }}</td>
              <td>{{ p.premiumInForce | currency:'EUR':'symbol':'1.2-2' }}</td>
              <td><a [routerLink]="['/policies', p.id]">Open</a></td>
            </tr>
          }
        </tbody>
      </table>

      @if (!loading && !items.length && !error) {
        <p class="muted">No policies found.</p>
      }

      <div class="pager">
        <button type="button" (click)="search(page - 1)" [disabled]="page <= 1 || loading">Previous</button>
        <span>Page {{ page }} / {{ totalPages }} ({{ totalCount }} total)</span>
        <button type="button" (click)="search(page + 1)" [disabled]="page >= totalPages || loading">Next</button>
      </div>
    </section>
  `,
  styles: [`
    .filters { display: flex; gap: 0.75rem; flex-wrap: wrap; margin-bottom: 1rem; }
    .filters input { flex: 1; min-width: 220px; }
    .pager { display: flex; gap: 1rem; align-items: center; margin-top: 1rem; }
  `]
})
export class PolicySearchPageComponent implements OnInit {
  private readonly api = inject(ApiService);

  q = '';
  status: PolicyDisplayStatus | '' = '';
  items: PolicySummary[] = [];
  page = 1;
  pageSize = 10;
  totalCount = 0;
  loading = false;
  error: ApiError | null = null;

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount / this.pageSize));
  }

  ngOnInit(): void {
    this.search(1);
  }

  search(page: number): void {
    if (page < 1) {
      return;
    }
    this.error = null;
    this.loading = true;
    this.api.searchPolicies(this.q, this.status, page, this.pageSize).subscribe({
      next: (res) => {
        this.items = res.items;
        this.page = res.page;
        this.totalCount = res.totalCount;
        this.loading = false;
      },
      error: (e: ApiError) => {
        this.error = e;
        this.loading = false;
      }
    });
  }
}
