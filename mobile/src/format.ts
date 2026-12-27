export function formatInr(amount: number | null | undefined, currency = 'INR'): string {
  if (amount === null || amount === undefined || Number.isNaN(amount)) {
    return 'Amount unavailable';
  }

  try {
    return new Intl.NumberFormat('en-IN', {
      style: 'currency',
      currency,
      maximumFractionDigits: 2,
    }).format(amount);
  } catch {
    return `${currency} ${amount.toFixed(2)}`;
  }
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return 'Date unavailable';
  }

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return 'Date unavailable';
  }

  return new Intl.DateTimeFormat('en-IN', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date);
}

export function formatDirection(direction: string): string {
  if (direction === 'credit') {
    return 'Credit';
  }
  if (direction === 'debit') {
    return 'Debit';
  }
  return 'Unknown';
}

export function formatStatus(status: string): string {
  if (!status) {
    return 'Unknown';
  }
  return status.charAt(0).toUpperCase() + status.slice(1).replace(/_/g, ' ');
}

export function formatGmailStatus(status: string | null | undefined): string {
  if (status === 'connected') {
    return 'Connected';
  }
  if (status === 'reconnect_required') {
    return 'Reconnect needed';
  }
  if (status === 'disconnected') {
    return 'Disconnected';
  }
  return status ? formatStatus(status) : 'Unknown';
}

export function formatEventType(eventType: string): string {
  if (eventType === 'status_update') {
    return 'Status update';
  }
  return formatStatus(eventType);
}

export function formatConfidence(confidence: number | null | undefined): string | null {
  if (confidence === null || confidence === undefined || Number.isNaN(confidence)) {
    return null;
  }
  return `${Math.round(confidence * 100)}% confidence`;
}

export function daysAgoIso(days: number, now = new Date()): { from: string; to: string } {
  const to = new Date(now);
  const from = new Date(now);
  from.setDate(from.getDate() - days);
  return { from: from.toISOString(), to: to.toISOString() };
}
