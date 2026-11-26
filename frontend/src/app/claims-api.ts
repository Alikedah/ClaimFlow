import { HttpClient, HttpHeaders } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface User {
  id: string;
  displayName: string;
  market: string;
  currency: string | null;
  roles: string[];
}
export interface Session {
  accessToken: string;
  user: User;
}
export interface ClaimSummary {
  id: string;
  reference: string;
  status: string;
  type: string;
  currency: string;
  claimedAmount: number;
  officerId: string | null;
  updatedAt: string;
  incidentDate: string;
}
export interface ClaimDetail {
  summary: ClaimSummary;
  incidentDate: string;
  description: string;
  estimatedAmount: number | null;
  approvedAmount: number | null;
  settledAmount: number;
  decisionReason: string | null;
  informationRequests: { id: string; prompt: string; response: string | null }[];
}
export interface HistoryItem {
  action: string;
  newStatus: string;
  timestamp: string;
}
export interface Dashboard {
  totalClaims: number;
  openClaims: number;
  unassignedClaims: number;
  myActiveClaims: number;
  completedClaims: number;
  statuses: { status: string; count: number }[];
  workload: {
    officerId: string;
    displayName: string;
    openClaims: number;
    settledClaims: number;
    rejectedClaims: number;
    completedClaims: number;
  }[];
  liabilities: { currency: string; outstandingMinorUnits: number; unknownEstimates: number }[];
}
export interface PersonalDashboard {
  totalClaims: number;
  activeClaims: number;
  awaitingResponse: number;
  approvedAwaitingSettlement: number;
  completedClaims: number;
  recentClaims: ClaimSummary[];
}
export interface ClaimInput {
  type: string;
  incidentDate: string;
  description: string;
  claimedAmount: number | null;
}
type ActionInput = { amount: number | null } | { text: string } | null;

@Service()
export class ClaimsApi {
  private readonly http = inject(HttpClient);
  private readonly base = 'https://localhost:7178/api/v1';

  login(email: string, password: string) {
    return firstValueFrom(this.http.post<Session>(this.base + '/auth/login', { email, password }));
  }

  list(token: string, page: number, status = '', assignment = '') {
    const query = new URLSearchParams({ page: String(page) });
    if (status) query.set('status', status);
    if (assignment) query.set('assignment', assignment);
    return this.get<ClaimSummary[]>(token, '/claims?' + query);
  }

  details(token: string, id: string) {
    return this.get<ClaimDetail>(token, '/claims/' + id);
  }

  history(token: string, id: string) {
    return this.get<HistoryItem[]>(token, '/claims/' + id + '/history');
  }

  dashboard(token: string) {
    return this.get<Dashboard>(token, '/dashboard/summary');
  }

  personalDashboard(token: string) {
    return this.get<PersonalDashboard>(token, '/dashboard/personal');
  }

  submit(token: string, claim: ClaimInput) {
    return this.post<ClaimDetail>(token, '/claims', claim);
  }

  act(token: string, id: string, action: string, input: ActionInput) {
    return this.post<ClaimDetail>(token, '/claims/' + id + '/' + action, input);
  }

  private get<T>(token: string, path: string) {
    return firstValueFrom(this.http.get<T>(this.base + path, { headers: this.headers(token) }));
  }

  private post<T>(token: string, path: string, body: ClaimInput | ActionInput) {
    return firstValueFrom(
      this.http.post<T>(this.base + path, body, { headers: this.headers(token) }),
    );
  }

  private headers(token: string) {
    return new HttpHeaders({ Authorization: 'Bearer ' + token });
  }
}
