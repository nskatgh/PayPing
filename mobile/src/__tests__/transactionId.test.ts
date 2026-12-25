import { transactionIdFromNotificationData } from '../notifications/transactionId';

test('accepts a UUID transaction id from notification data', () => {
  expect(
    transactionIdFromNotificationData({
      transactionId: '2f1c0a4e-6b77-4d2a-9c1f-8a0b1c2d3e4f',
    }),
  ).toBe('2f1c0a4e-6b77-4d2a-9c1f-8a0b1c2d3e4f');
});

test('rejects missing or untrusted notification ids', () => {
  expect(transactionIdFromNotificationData(undefined)).toBeNull();
  expect(transactionIdFromNotificationData({ transactionId: 'not-a-uuid' })).toBeNull();
  expect(transactionIdFromNotificationData({ transactionId: { nested: true } })).toBeNull();
});
