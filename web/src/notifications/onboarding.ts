const STORAGE_KEY = 'payping-notify-onboard';

export function markNotificationOnboardingDone(): void {
  localStorage.setItem(STORAGE_KEY, 'done');
}

export function isNotificationOnboardingDone(): boolean {
  return localStorage.getItem(STORAGE_KEY) === 'done';
}
