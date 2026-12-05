import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes/new' },
  { path: '**', redirectTo: 'quotes/new' }
];
