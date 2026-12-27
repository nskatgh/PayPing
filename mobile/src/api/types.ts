export type CurrentUser = {
  id: string;
  email: string | null;
  status: string;
  createdAt: string;
  updatedAt: string;
};

export type GmailConnectionStatus = 'connected' | 'reconnect_required' | 'disconnected' | string;

export type GmailConnection = {
  status: GmailConnectionStatus;
  gmailAddress: string | null;
  grantedScopes: string[];
};

export type GmailConnectSession = {
  authorizationUrl: string;
  expiresAt: string;
};

export type TransactionDirection = 'credit' | 'debit' | 'unknown';
export type TransactionStatus =
  | 'success'
  | 'failed'
  | 'pending'
  | 'reversed'
  | 'refunded'
  | 'unknown';

export type TransactionListItem = {
  id: string;
  direction: TransactionDirection | string;
  amount: number | null;
  currency: string;
  status: TransactionStatus | string;
  counterpartyName: string | null;
  counterpartyUpiId: string | null;
  maskedAccountIdentifier: string | null;
  bankName: string | null;
  utrReference: string | null;
  transactionAt: string | null;
  firstDetectedAt: string;
  lastUpdatedAt: string;
  confidence: number | null;
  provenance: string;
};

export type TransactionEvent = {
  id: string;
  eventType: string;
  eventStatus: string;
  amount: number | null;
  eventAt: string | null;
  parserName: string;
  parserVersion: string;
  confidence: number | null;
  sourceGmailMessageId: string | null;
  sourceReceivedAt: string | null;
  createdAt: string;
};

export type TransactionDetail = TransactionListItem & {
  events: TransactionEvent[];
};

export type TransactionListResponse = {
  items: TransactionListItem[];
  nextCursor: string | null;
};

export type TransactionListQuery = {
  from?: string;
  to?: string;
  direction?: string;
  status?: string;
  bank?: string;
  q?: string;
  cursor?: string;
  limit?: number;
};

export type DashboardSummary = {
  from: string;
  to: string;
  currency: string;
  detectedCreditTotal: number;
  detectedDebitTotal: number;
  detectedCreditCount: number;
  detectedDebitCount: number;
  description: string;
};

export type DeviceRegistration = {
  id: string;
  platform: string;
  appVersion: string | null;
  status: string;
  lastSeenAt: string;
};

export type AccountDeletionResponse = {
  status: string;
};

export type NotificationPreferences = {
  notifyCredits: boolean;
  notifyDebits: boolean;
  notifyStatusUpdates: boolean;
};

export type ProblemDetails = {
  title?: string;
  detail?: string;
  status?: number;
};
