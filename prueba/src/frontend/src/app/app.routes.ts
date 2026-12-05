import { Routes } from '@angular/router';
import { QuotePageComponent } from './pages/quote-page.component';
import { PolicySearchPageComponent } from './pages/policy-search-page.component';
import { PolicyDetailPageComponent } from './pages/policy-detail-page.component';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes/new' },
  { path: 'quotes/new', component: QuotePageComponent },
  { path: 'policies', component: PolicySearchPageComponent },
  { path: 'policies/:id', component: PolicyDetailPageComponent },
  { path: '**', redirectTo: 'quotes/new' }
];
