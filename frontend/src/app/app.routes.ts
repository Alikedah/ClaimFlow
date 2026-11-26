import { Routes } from '@angular/router';

// The root workspace renders the selected view. These componentless routes own its URLs.
export const routes: Routes = [
  { path: 'login', children: [] },
  { path: 'dashboard', data: { view: 'dashboard' }, children: [] },
  { path: 'my-claims', data: { view: 'claims', officer: false }, children: [] },
  { path: 'new-claim', data: { view: 'submit', officer: false }, children: [] },
  { path: 'queue', data: { view: 'claims', officer: true }, children: [] },
  { path: 'my-assignments', data: { view: 'mine', officer: true }, children: [] },
  { path: 'team', data: { view: 'team', officer: true }, children: [] },
  { path: 'claims/:id', data: { view: 'detail' }, children: [] },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: '**', redirectTo: 'dashboard' },
];
