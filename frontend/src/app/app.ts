import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { NavigationEnd, Router } from '@angular/router';
import {
  ClaimDetail,
  ClaimSummary,
  ClaimsApi,
  Dashboard,
  HistoryItem,
  PersonalDashboard,
  Session,
} from './claims-api';
import { formatMoney, majorInput, parseMinorUnits } from './money';

type View = 'dashboard' | 'claims' | 'submit' | 'mine' | 'team' | 'detail';
type WorkflowAction = {
  value: string;
  label: string;
  field?: string;
  kind?: 'amount' | 'text';
  confirm?: boolean;
};

const actions: Record<string, WorkflowAction[]> = {
  Submitted: [{ value: 'assign', label: 'Pick up claim' }],
  UnderReview: [
    {
      value: 'assess',
      label: 'Start assessment',
      kind: 'amount',
      field: 'Estimated claim amount (optional)',
    },
    {
      value: 'request-information',
      label: 'Request information',
      kind: 'text',
      field: 'Information required',
    },
  ],
  Assessment: [
    {
      value: 'approve',
      label: 'Approve claim',
      kind: 'amount',
      field: 'Approved amount',
      confirm: true,
    },
    {
      value: 'reject',
      label: 'Reject claim',
      kind: 'text',
      field: 'Rejection reason',
      confirm: true,
    },
    {
      value: 'request-information',
      label: 'Request information',
      kind: 'text',
      field: 'Information required',
    },
  ],
  Approved: [
    {
      value: 'settle',
      label: 'Record settlement',
      kind: 'amount',
      field: 'Settlement amount',
      confirm: true,
    },
  ],
};
const statusLabels: Record<string, string> = {
  Submitted: 'Submitted',
  UnderReview: 'Under review',
  Assessment: 'Assessment in progress',
  AwaitingInformation: 'Awaiting information',
  Approved: 'Approved — awaiting settlement',
  Settled: 'Settled',
  Rejected: 'Rejected',
};
const historyLabels: Record<string, string> = {
  ClaimSubmitted: 'Claim submitted',
  ClaimAssigned: 'Officer picked up claim',
  ClaimAssessmentStarted: 'Assessment started',
  InformationRequested: 'Additional information requested',
  InformationProvided: 'Claimant provided information',
  ClaimApproved: 'Claim approved',
  ClaimRejected: 'Claim rejected',
  ClaimSettled: 'Settlement recorded',
};
const claimantNav = [
  { value: 'dashboard', label: 'Dashboard' },
  { value: 'claims', label: 'My Claims' },
  { value: 'submit', label: 'Submit Claim' },
] as const;
const officerNav = [
  { value: 'dashboard', label: 'Dashboard' },
  { value: 'claims', label: 'Claim Queue' },
  { value: 'mine', label: 'My Assigned Claims' },
  { value: 'team', label: 'Team Workload' },
] as const;

@Component({
  imports: [DatePipe, NgTemplateOutlet, ReactiveFormsModule],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  private readonly api = inject(ClaimsApi);
  private readonly forms = inject(FormBuilder);
  private readonly router = inject(Router);
  private routePending = false;
  protected readonly money = formatMoney;
  protected readonly historyLabels = historyLabels;
  protected readonly statuses = Object.keys(statusLabels);
  protected readonly session = signal<Session | null>(null);
  protected readonly officer = computed(
    () => this.session()?.user.roles.includes('Officer') ?? false,
  );
  protected readonly navigation = computed(() => (this.officer() ? officerNav : claimantNav));
  protected readonly currency = computed(() => this.session()?.user.currency ?? '');
  protected readonly view = signal<View>('dashboard');
  protected readonly claims = signal<ClaimSummary[]>([]);
  protected readonly selected = signal<ClaimDetail | null>(null);
  protected readonly dashboard = signal<Dashboard | null>(null);
  protected readonly personal = signal<PersonalDashboard | null>(null);
  protected readonly history = signal<HistoryItem[]>([]);
  protected readonly page = signal(1);
  protected readonly statusFilter = signal('');
  protected readonly unassigned = signal(false);
  protected readonly activeAction = signal<WorkflowAction | null>(null);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly busy = signal(false);
  protected readonly loginForm = this.forms.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  protected readonly submission = this.forms.nonNullable.group({
    type: 'Motor',
    incidentDate: ['', Validators.required],
    description: ['', [Validators.required, Validators.maxLength(2000)]],
    amount: ['', Validators.required],
  });
  protected readonly actionInput = this.forms.nonNullable.control('');
  protected readonly availableActions = computed((): WorkflowAction[] => {
    const summary = this.selected()?.summary;
    const user = this.session()?.user;
    if (!summary || !user) return [];
    if (!this.officer()) {
      return summary.status === 'AwaitingInformation'
        ? [
            {
              value: 'information-response',
              label: 'Send response',
              kind: 'text',
              field: 'Your response',
            },
          ]
        : [];
    }
    return (summary.status === 'Submitted' && !summary.officerId) || summary.officerId === user.id
      ? (actions[summary.status] ?? [])
      : [];
  });

  protected statusLabel(status: string) {
    return status === 'AwaitingInformation' && !this.officer()
      ? 'Awaiting your information'
      : (statusLabels[status] ?? status);
  }

  constructor() {
    this.router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationEnd) {
        this.notice.set('');
        this.syncRoute();
      }
    });
  }

  protected officerName(id: string | null) {
    if (!id) return 'Unassigned';
    if (id === this.session()?.user.id) return 'You';
    return (
      this.dashboard()?.workload.find((person) => person.officerId === id)?.displayName ??
      'Assigned officer'
    );
  }

  protected statusCount(status: string) {
    return this.dashboard()?.statuses.find((item) => item.status === status)?.count ?? 0;
  }

  protected login() {
    if (this.loginForm.invalid || this.busy()) return;
    const input = this.loginForm.getRawValue();
    this.loginForm.controls.password.reset();
    void this.run(async () => {
      this.session.set(await this.api.login(input.email, input.password));
      await this.router.navigate(['/dashboard'], { replaceUrl: true });
    });
  }

  protected signOut() {
    if (!this.busy()) this.clearSession();
  }

  private clearSession() {
    this.session.set(null);
    this.view.set('dashboard');
    this.selected.set(null);
    this.history.set([]);
    this.claims.set([]);
    this.dashboard.set(null);
    this.personal.set(null);
    this.submission.reset();
    this.actionInput.reset();
    this.activeAction.set(null);
    this.page.set(1);
    this.statusFilter.set('');
    this.unassigned.set(false);
    this.notice.set('');
    this.error.set('');
    this.loginForm.reset();
    void this.router.navigate(['/login'], { replaceUrl: true });
  }

  protected navigate(view: View, status = '') {
    if (this.busy()) return;
    const path = { dashboard: 'dashboard', claims: this.officer() ? 'queue' : 'my-claims',
      submit: 'new-claim', mine: 'my-assignments', team: 'team', detail: '' }[view];
    const target = this.router.createUrlTree(['/' + path], { queryParams: status ? { status } : {} });
    if (this.router.serializeUrl(target) === this.router.url) this.syncRoute();
    else void this.router.navigateByUrl(target);
  }

  protected filter(status: string, unassigned: boolean) {
    this.navigateList(1, status, unassigned);
  }

  protected loadPage(page: number) {
    this.navigateList(page, this.statusFilter(), this.unassigned());
  }

  private navigateList(page: number, status: string, unassigned: boolean) {
    if (this.busy()) return;
    void this.router.navigate([], {
      queryParams: { page: page > 1 ? page : null, status: status || null, unassigned: unassigned ? 1 : null },
    });
  }

  protected open(id: string) {
    if (!this.busy()) void this.router.navigate(['/claims', id]);
  }

  private syncRoute() {
    const route = this.router.routerState.snapshot.root.firstChild;
    const view = route?.data['view'] as View | undefined;
    if (!this.session()) {
      if (view) void this.router.navigate(['/login'], { replaceUrl: true });
      return;
    }
    const requiredOfficer = route?.data['officer'];
    if (!view || (requiredOfficer !== undefined && requiredOfficer !== this.officer())) {
      void this.router.navigate(['/dashboard'], { replaceUrl: true });
      return;
    }
    this.view.set(view);
    this.selected.set(null);
    this.history.set([]);
    this.activeAction.set(null);
    if (view === 'claims' || view === 'mine') this.claims.set([]);
    if (this.busy()) {
      this.routePending = true;
      return;
    }
    this.routePending = false;
    void this.run(async () => {
      if (view === 'detail') {
        await this.loadClaim(route!.paramMap.get('id')!);
      } else if (view === 'claims' || view === 'mine') {
        this.statusFilter.set(route!.queryParamMap.get('status') || '');
        this.unassigned.set(route!.queryParamMap.get('unassigned') === '1');
        const page = Number(route!.queryParamMap.get('page'));
        await this.loadList(Number.isInteger(page) && page >= 1 && page <= 100000 ? page : 1);
      } else if (view === 'dashboard' || view === 'team') {
        await this.refreshSummary();
      }
    }, false);
  }

  protected async copyReference(reference: string) {
    const session = this.session();
    let message = 'Reference copied.';
    try {
      await navigator.clipboard.writeText(reference);
    } catch {
      message = 'Copy the full reference from the claim header.';
    }
    if (this.session() === session) this.notice.set(message);
  }

  protected submit() {
    if (this.submission.invalid) return;
    const { amount, ...input } = this.submission.getRawValue();
    const claimedAmount = parseMinorUnits(amount);
    if (!claimedAmount) {
      this.error.set('Enter a positive amount with up to two decimals, using a period.');
      return;
    }
    void this.run(async () => {
      const url = this.router.url;
      const claim = await this.api.submit(this.token, { ...input, claimedAmount });
      this.submission.reset();
      if (this.router.url === url) await this.router.navigate(['/claims', claim.summary.id]);
      this.notice.set('Claim submitted. Reference: ' + claim.summary.reference);
      await this.refreshSummary();
    });
  }

  protected chooseAction(action: WorkflowAction) {
    this.activeAction.set(action);
    this.actionInput.reset(
      action.value === 'settle' ? majorInput(this.selected()?.approvedAmount ?? null) : '',
    );
    this.error.set('');
  }

  protected apply() {
    const action = this.activeAction();
    const id = this.selected()?.summary.id;
    if (!action || !id || this.busy()) return;
    const input = this.actionInput.value.trim();
    const amount = parseMinorUnits(input);
    if (
      action.kind === 'amount' &&
      (action.value === 'assess' ? input !== '' && amount === null : !amount)
    ) {
      this.error.set('Enter a valid amount with up to two decimals, using a period.');
      return;
    }
    if (action.kind === 'text' && (!input || input.length > 2000)) {
      this.error.set('Enter a response of 1–2,000 characters.');
      return;
    }
    if (action.confirm && !window.confirm(action.label + '?')) return;
    void this.run(async () => {
      const url = this.router.url;
      await this.api.act(
        this.token,
        id,
        action.value,
        action.kind === 'amount' ? { amount } : action.kind === 'text' ? { text: input } : null,
      );
      this.notice.set('Claim updated.');
      if (this.router.url === url) await this.loadClaim(id);
      await this.refreshSummary();
    });
  }

  private get token() {
    return this.session()?.accessToken ?? '';
  }

  private async loadList(page: number) {
    const url = this.router.url;
    const assignment = this.view() === 'mine' ? 'Mine' : this.unassigned() ? 'Unassigned' : '';
    const claims = await this.api.list(this.token, page, this.statusFilter(), assignment);
    if (this.router.url === url) {
      this.claims.set(claims);
      this.page.set(page);
    }
  }

  private async refreshSummary() {
    if (this.officer()) this.dashboard.set(await this.api.dashboard(this.token));
    else this.personal.set(await this.api.personalDashboard(this.token));
  }

  private async loadClaim(id: string) {
    const url = this.router.url;
    const detail = await this.api.details(this.token, id);
    const history = await this.api.history(this.token, id);
    if (this.router.url === url) this.showClaim(detail, history);
  }

  private showClaim(detail: ClaimDetail, history: HistoryItem[]) {
    this.selected.set(detail);
    this.history.set(history);
    this.activeAction.set(null);
    this.actionInput.reset();
  }

  private async run(operation: () => Promise<void>, clearNotice = true) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    if (clearNotice) this.notice.set('');
    try {
      await operation();
    } catch (error) {
      const response = error instanceof HttpErrorResponse ? error : null;
      if (response?.status === 401 && this.session()) this.clearSession();
      this.error.set(
        response?.status === 0
          ? 'Unable to reach the API. Check that it is running and HTTPS is trusted.'
          : response?.status === 401
            ? 'Sign in with valid credentials.'
            : response?.status === 429
              ? 'Too many sign-in attempts. Wait a minute and try again.'
              : (response?.error?.detail ??
                response?.error?.title ??
                'The request failed. Try again.'),
      );
    } finally {
      this.busy.set(false);
      if (this.routePending) {
        this.routePending = false;
        this.syncRoute();
      }
    }
  }
}
