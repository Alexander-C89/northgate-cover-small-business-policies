import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import {
  ApiError,
  BusinessType,
  PagedResult,
  PolicyDetail,
  PolicyDisplayStatus,
  PolicySummary,
  Quote
} from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = 'http://localhost:5080/api';

  createQuote(body: {
    businessName: string;
    businessType: BusinessType;
    insuredValue: number;
    startDate: string;
  }): Observable<Quote> {
    return this.http.post<Quote>(`${this.base}/quotes`, body).pipe(catchError(this.mapError));
  }

  getQuote(id: string): Observable<Quote> {
    return this.http.get<Quote>(`${this.base}/quotes/${id}`).pipe(catchError(this.mapError));
  }

  approveQuote(id: string, reason?: string): Observable<Quote> {
    return this.http
      .post<Quote>(`${this.base}/quotes/${id}/approve`, { reason: reason ?? null })
      .pipe(catchError(this.mapError));
  }

  issueQuote(id: string): Observable<PolicyDetail> {
    return this.http.post<PolicyDetail>(`${this.base}/quotes/${id}/issue`, {}).pipe(catchError(this.mapError));
  }

  searchPolicies(q: string, status: PolicyDisplayStatus | '', page: number, pageSize = 10): Observable<PagedResult<PolicySummary>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (q.trim()) {
      params = params.set('q', q.trim());
    }
    if (status) {
      params = params.set('status', status);
    }
    return this.http
      .get<PagedResult<PolicySummary>>(`${this.base}/policies`, { params })
      .pipe(catchError(this.mapError));
  }

  getPolicy(id: string): Observable<PolicyDetail> {
    return this.http.get<PolicyDetail>(`${this.base}/policies/${id}`).pipe(catchError(this.mapError));
  }

  endorse(id: string, body: { insuredValue: number; effectiveDate: string; reason: string }): Observable<PolicyDetail> {
    return this.http
      .post<PolicyDetail>(`${this.base}/policies/${id}/endorsements`, body)
      .pipe(catchError(this.mapError));
  }

  cancel(id: string, body: { effectiveDate: string; reason: string }): Observable<PolicyDetail> {
    return this.http
      .post<PolicyDetail>(`${this.base}/policies/${id}/cancellations`, body)
      .pipe(catchError(this.mapError));
  }

  private mapError = (err: HttpErrorResponse) => {
    const apiError = err.error as ApiError | undefined;
    if (apiError?.code && apiError?.message) {
      return throwError(() => apiError);
    }
    return throwError(() => ({
      code: 'HTTP_ERROR',
      message: err.message || 'Request failed',
      details: []
    } satisfies ApiError));
  };
}
