import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ClaimDetail, ClaimSummary, ClaimsApi, Dashboard, HistoryItem, Session } from './claims-api';

const officerActions: Record<string, { value: string; label: string; input?: 'amount' | 'text' }[]> = {
  Submitted: [{ value: 'assign', label: 'Pick up claim' }],
  UnderReview: [
    { value: 'assess', label: 'Start assessment', input: 'amount' },
    { value: 'request-information', label: 'Request information', input: 'text' },
  ],
  Assessment: [
    { value: 'approve', label: 'Approve', input: 'amount' },
    { value: 'reject', label: 'Reject', input: 'text' },
    { value: 'request-information', label: 'Request information', input: 'text' },
  ],
  Approved: [{ value: 'settle', label: 'Record settlement', input: 'amount' }],
};

@Component({
  imports: [DatePipe, ReactiveFormsModule],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  private readonly api = inject(ClaimsApi);
  private readonly forms = inject(FormBuilder);
  protected readonly session = signal<Session | null>(null);
  protected readonly officer = computed(() => this.session()?.user.roles.includes('Officer') ?? false);
  protected readonly claims = signal<ClaimSummary[]>([]);
  protected readonly selected = signal<ClaimDetail | null>(null);
  protected readonly dashboard = signal<Dashboard | null>(null);
  protected readonly history = signal<HistoryItem[]>([]);
  protected readonly page = signal(1);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly loginForm = this.forms.nonNullable.group({
    email: ['', [Validators.required, Validators.email]], password: ['', Validators.required],
  });
  protected readonly submission = this.forms.group({
    type: this.forms.nonNullable.control('Motor'),
    incidentDate: this.forms.nonNullable.control('', Validators.required),
    description: this.forms.nonNullable.control('', [Validators.required, Validators.maxLength(2000)]),
    claimedAmount: this.forms.control<number | null>(null, [Validators.required, Validators.min(1)]),
  });
  protected readonly action = this.forms.group({
    amount: this.forms.control<number | null>(null, Validators.min(0)),
    text: this.forms.nonNullable.control('', Validators.maxLength(2000)),
  });
  protected readonly availableActions = computed(() => {
    const summary = this.selected()?.summary;
    const user = this.session()?.user;
    if (!summary || !user) return [];
    if (!this.officer()) {
      return summary.status === 'AwaitingInformation'
        ? [{ value: 'information-response', label: 'Send response', input: 'text' as const }] : [];
    }
    return summary.status === 'Submitted' || summary.officerId === user.id
      ? officerActions[summary.status] ?? [] : [];
  });

  protected login() {
    if (this.loginForm.invalid) return;
    const input = this.loginForm.getRawValue();
    void this.run(async () => {
      this.session.set(await this.api.login(input.email, input.password));
      await this.refresh(1);
    });
    this.loginForm.controls.password.reset();
  }

  protected signOut() {
    this.session.set(null);
    this.selected.set(null);
    this.history.set([]);
    this.claims.set([]);
    this.dashboard.set(null);
    this.submission.reset();
    this.action.reset();
    this.page.set(1);
    this.error.set('');
  }

  protected loadPage(page: number) {
    void this.run(() => this.refresh(page));
  }

  protected open(id: string) {
    void this.run(() => this.loadClaim(id));
  }

  protected submit() {
    if (this.submission.invalid) return;
    void this.run(async () => {
      const claim = await this.api.submit(this.token, this.submission.getRawValue());
      this.submission.reset();
      await this.refresh(1);
      await this.loadClaim(claim.summary.id);
    });
  }

  protected apply(value: string, input?: 'amount' | 'text') {
    const id = this.selected()?.summary.id;
    if (!id) return;
    const { amount, text } = this.action.getRawValue();
    if ((input === 'text' && !text.trim()) || (input === 'amount' && value !== 'assess' && !amount)) {
      this.error.set('Enter the information required for this action.');
      return;
    }
    void this.run(async () => {
      await this.api.act(this.token, id, value, input === 'amount' ? { amount } : input === 'text' ? { text } : null);
      await this.loadClaim(id);
      await this.refresh(this.page());
    });
  }

  private get token() {
    return this.session()?.accessToken ?? '';
  }

  private async refresh(page: number) {
    this.claims.set(await this.api.list(this.token, page));
    this.page.set(page);
    if (this.officer()) this.dashboard.set(await this.api.dashboard(this.token));
  }

  private async loadClaim(id: string) {
    const [detail, history] = await Promise.all([this.api.details(this.token, id), this.api.history(this.token, id)]);
    this.selected.set(detail);
    this.history.set(history);
    this.action.reset({ amount: detail.approvedAmount, text: '' });
  }

  private async run(operation: () => Promise<void>) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      await operation();
    } catch (error) {
      const response = error instanceof HttpErrorResponse ? error : null;
      if (response?.status === 401 && this.session()) this.signOut();
      this.error.set(response?.status === 0 ? 'Unable to reach the API. Check that it is running and HTTPS is trusted.'
        : response?.status === 401 ? 'Sign in with valid credentials.'
        : response?.error?.detail ?? response?.error?.title ?? 'The request failed. Try again.');
    } finally {
      this.busy.set(false);
    }
  }
}
