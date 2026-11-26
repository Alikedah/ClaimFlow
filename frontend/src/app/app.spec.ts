import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { App } from './app';
import { routes } from './app.routes';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render title', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Insurance claims workspace');
  });

  it('uses the login token to retrieve and render the claimant list', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const email = page.querySelector<HTMLInputElement>('input[type=email]')!;
    const password = page.querySelector<HTMLInputElement>('input[type=password]')!;
    email.value = 'claimant@example.test';
    email.dispatchEvent(new Event('input'));
    password.value = 'test-only';
    password.dispatchEvent(new Event('input'));
    page.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));

    const base = 'https://localhost:7178/api/v1';
    const login = http.expectOne(base + '/auth/login');
    expect(login.request.method).toBe('POST');
    login.flush({
      accessToken: 'test-token',
      user: { id: 'one', market: 'MY', currency: 'MYR', displayName: 'Demo', roles: ['Claimant'] },
    });
    await Promise.resolve();

    const summary = await vi.waitFor(() => http.expectOne(base + '/dashboard/personal'));
    expect(summary.request.headers.get('Authorization')).toBe('Bearer test-token');
    fixture.detectChanges();
    const signOut = [...page.querySelectorAll('button')].find(
      (button) => button.textContent?.trim() === 'Sign out',
    )!;
    const waitUntilIdle = () =>
      vi.waitFor(() => {
        fixture.detectChanges();
        expect(signOut.disabled).toBe(false);
      });
    expect(signOut.disabled).toBe(true);
    summary.flush({
      totalClaims: 26,
      activeClaims: 26,
      awaitingResponse: 0,
      approvedAwaitingSettlement: 0,
      completedClaims: 0,
      recentClaims: [],
    });
    await waitUntilIdle();
    expect(page.textContent).toContain('26');
    [...page.querySelectorAll<HTMLButtonElement>('nav button')]
      .find((button) => button.textContent?.trim() === 'My Claims')!
      .click();

    const list = await vi.waitFor(() => http.expectOne(base + '/claims?page=1'));
    expect(list.request.headers.get('Authorization')).toBe('Bearer test-token');
    list.flush([
      {
        id: 'claim-one',
        reference: 'CF-TEST',
        type: 'Motor',
        status: 'Submitted',
        claimedAmount: 150050,
        currency: 'MYR',
        incidentDate: '2026-11-20',
        updatedAt: '2026-11-26T01:00:00Z',
      },
    ]);
    await waitUntilIdle();
    expect(page.textContent).toContain('My claims');
    expect(page.textContent).toContain('CF-TEST');
    expect(page.textContent).toContain('MYR 1,500.50');
    signOut.click();
    fixture.detectChanges();
    expect(page.textContent).not.toContain('CF-TEST');
    expect(page.textContent).toContain('Sign in');
    http.verify();
  });
});
