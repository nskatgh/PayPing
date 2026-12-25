const TRANSACTION_ID_PATTERN =
  /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;

export function transactionIdFromNotificationData(
  data: { [key: string]: string | object } | undefined,
): string | null {
  const value = data?.transactionId;
  if (typeof value !== 'string') {
    return null;
  }
  const trimmed = value.trim();
  return TRANSACTION_ID_PATTERN.test(trimmed) ? trimmed : null;
}
