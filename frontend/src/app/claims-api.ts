import { HttpClient, HttpHeaders } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface User {
  id: string;
  displayName: string;
  market: string;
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
  openClaims: number;
  unassignedClaims: number;
  statuses: { status: string; count: number }[];
  workload: { officerId: string; openClaims: number }[];
  liabilities: { currency: string; outstandingMinorUnits: number; unknownEstimates: number }[];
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

  list(token: string, page: number) {
    return this.get<ClaimSummary[]>(token, '/claims?page=' + page);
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
    return firstValueFrom(this.http.post<T>(this.base + path, body, { headers: this.headers(token) }));
  }

  private headers(token: string) {
    return new HttpHeaders({ Authorization: 'Bearer ' + token });
  }
}
