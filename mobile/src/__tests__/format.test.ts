import {
  daysAgoIso,
  formatDirection,
  formatEventType,
  formatGmailStatus,
  formatInr,
  formatStatus,
} from '../format';

test('formats INR amounts', () => {
  expect(formatInr(1250)).toContain('1,250');
});

test('labels missing amounts', () => {
  expect(formatInr(null)).toBe('Amount unavailable');
});

test('formats direction and status labels', () => {
  expect(formatDirection('credit')).toBe('Credit');
  expect(formatStatus('refunded')).toBe('Refunded');
});

test('maps Gmail and event statuses to friendly labels', () => {
  expect(formatGmailStatus('reconnect_required')).toBe('Reconnect needed');
  expect(formatGmailStatus('connected')).toBe('Connected');
  expect(formatEventType('status_update')).toBe('Status update');
});

test('builds an ISO date range', () => {
  const now = new Date('2026-12-25T00:00:00.000Z');
  const range = daysAgoIso(7, now);
  expect(range.to).toBe(now.toISOString());
  expect(new Date(range.from).getTime()).toBeLessThan(now.getTime());
});
