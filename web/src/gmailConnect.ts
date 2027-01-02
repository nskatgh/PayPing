export const GMAIL_CONNECT_MESSAGE = 'payping-gmail-connect';

export type GmailConnectMessage = {
  type: typeof GMAIL_CONNECT_MESSAGE;
  ok: boolean;
  reason?: string;
};

export function isGmailConnectMessage(data: unknown): data is GmailConnectMessage {
  return (
    typeof data === 'object' &&
    data !== null &&
    'type' in data &&
    (data as GmailConnectMessage).type === GMAIL_CONNECT_MESSAGE
  );
}

export function notifyGmailConnectOpener(ok: boolean, reason?: string): boolean {
  if (!window.opener || window.opener.closed) {
    return false;
  }
  const payload: GmailConnectMessage = { type: GMAIL_CONNECT_MESSAGE, ok, reason };
  window.opener.postMessage(payload, window.location.origin);
  window.close();
  return true;
}
