import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    })
      .compileComponents();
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
    expect(compiled.querySelector('h1')?.textContent).toContain('ClaimFlow');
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
    login.flush({ accessToken: 'test-token', user: { id: 'one', market: 'MY', displayName: 'Demo', roles: ['Claimant'] } });
    await Promise.resolve();

    const list = http.expectOne(base + '/claims?page=1');
    expect(list.request.headers.get('Authorization')).toBe('Bearer test-token');
    list.flush([{ id: 'claim-one', reference: 'CF-TEST', type: 'Motor', status: 'Submitted' }]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.textContent).toContain('My claims');
    expect(page.textContent).toContain('CF-TEST');
    http.verify();
  });
});
