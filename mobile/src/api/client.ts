import { getAuth, getIdToken } from '@react-native-firebase/auth';
import { API_BASE_URL } from '../config';
import { ApiError, readProblem } from './errors';
import type {
  AccountDeletionResponse,
  CurrentUser,
  DashboardSummary,
  DeviceRegistration,
  GmailConnectSession,
  GmailConnection,
  NotificationPreferences,
  TransactionDetail,
  TransactionListQuery,
  TransactionListResponse,
} from './types';

type RequestOptions = {
  method?: string;
  body?: unknown;
  auth?: boolean;
};

async function getAccessToken(): Promise<string> {
  const user = getAuth().currentUser;
  if (!user) {
    throw new ApiError(401, 'Unauthorized', 'Sign in to continue.');
  }
  return getIdToken(user);
}

function buildQuery(params: Record<string, string | number | undefined>): string {
  const search = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value === undefined || value === '') {
      return;
    }
    search.set(key, String(value));
  });
  const encoded = search.toString();
  return encoded ? `?${encoded}` : '';
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = {
    Accept: 'application/json',
  };

  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  if (options.auth !== false) {
    headers.Authorization = `Bearer ${await getAccessToken()}`;
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });

  if (response.status === 204) {
    return undefined as T;
  }

  if (!response.ok) {
    const problem = await readProblem(response);
    console.warn(`PayPing API ${options.method ?? 'GET'} ${path} failed with ${response.status}`);
    throw new ApiError(
      response.status,
      problem.title ?? 'Request failed',
      problem.detail ??
        `${problem.title ?? 'Request failed'} (${response.status})`,
    );
  }

  return (await response.json()) as T;
}

export const api = {
  getMe: () => request<CurrentUser>('/api/v1/me'),
  deleteAccount: () => request<AccountDeletionResponse>('/api/v1/me', { method: 'DELETE' }),
  getNotificationPreferences: () =>
    request<NotificationPreferences>('/api/v1/notification-preferences'),
  updateNotificationPreferences: (preferences: NotificationPreferences) =>
    request<NotificationPreferences>('/api/v1/notification-preferences', {
      method: 'PUT',
      body: preferences,
    }),
  getGmailConnection: () => request<GmailConnection>('/api/v1/gmail/connection'),
  createGmailConnectSession: () =>
    request<GmailConnectSession>('/api/v1/gmail/connect-sessions', { method: 'POST' }),
  disconnectGmail: () => request<void>('/api/v1/gmail/connection', { method: 'DELETE' }),
  getDashboardSummary: (from?: string, to?: string) =>
    request<DashboardSummary>(`/api/v1/dashboard/summary${buildQuery({ from, to })}`),
  listTransactions: (query: TransactionListQuery = {}) =>
    request<TransactionListResponse>(
      `/api/v1/transactions${buildQuery({
        from: query.from,
        to: query.to,
        direction: query.direction,
        status: query.status,
        bank: query.bank,
        q: query.q,
        cursor: query.cursor,
        limit: query.limit,
      })}`,
    ),
  getTransaction: (id: string) => request<TransactionDetail>(`/api/v1/transactions/${id}`),
  registerDevice: (platform: 'android' | 'ios', fcmToken: string, appVersion: string) =>
    request<DeviceRegistration>('/api/v1/devices', {
      method: 'POST',
      body: { platform, fcmToken, appVersion },
    }),
  deactivateDevice: (id: string) =>
    request<void>(`/api/v1/devices/${id}`, { method: 'DELETE' }),
};
