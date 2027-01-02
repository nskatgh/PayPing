const FLAG_KEY = 'payping-awaiting-first-sync';
const STARTED_KEY = 'payping-first-sync-started';
export const FIRST_SYNC_WAIT_MS = 120_000;

export function markAwaitingFirstSync(): void {
  sessionStorage.setItem(FLAG_KEY, '1');
  if (!sessionStorage.getItem(STARTED_KEY)) {
    sessionStorage.setItem(STARTED_KEY, String(Date.now()));
  }
}

export function clearAwaitingFirstSync(): void {
  sessionStorage.removeItem(FLAG_KEY);
  sessionStorage.removeItem(STARTED_KEY);
}

export function isAwaitingFirstSync(): boolean {
  return sessionStorage.getItem(FLAG_KEY) === '1';
}

export function firstSyncWaitExpired(): boolean {
  const started = Number(sessionStorage.getItem(STARTED_KEY) || 0);
  return started > 0 && Date.now() - started > FIRST_SYNC_WAIT_MS;
}
