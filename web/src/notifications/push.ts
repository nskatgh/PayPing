import { getMessaging, getToken, isSupported, onMessage } from 'firebase/messaging';
import { api } from '../api/client';
import { getFirebaseApp } from '../api/firebaseAuth';
import { APP_VERSION, FIREBASE_VAPID_KEY, isFirebaseConfigured } from '../config';

export type NotificationPermissionState = 'allowed' | 'denied' | 'unknown' | 'unsupported';

let registeredDeviceId: string | null = null;

export function getRegisteredDeviceId(): string | null {
  return registeredDeviceId;
}

export function isIosBrowser(): boolean {
  return /iPhone|iPad|iPod/i.test(navigator.userAgent);
}

export function isStandaloneDisplay(): boolean {
  return (
    window.matchMedia('(display-mode: standalone)').matches ||
    ('standalone' in navigator && Boolean((navigator as Navigator & { standalone?: boolean }).standalone))
  );
}

export async function getNotificationPermissionState(): Promise<NotificationPermissionState> {
  if (!(await isSupported()) || !('Notification' in window)) {
    return 'unsupported';
  }
  if (Notification.permission === 'granted') {
    return 'allowed';
  }
  if (Notification.permission === 'denied') {
    return 'denied';
  }
  return 'unknown';
}

export async function registerPushDevice(options?: { requestPermission?: boolean }): Promise<boolean> {
  if (!isFirebaseConfigured() || !FIREBASE_VAPID_KEY) {
    return false;
  }
  if (!(await isSupported())) {
    return false;
  }

  if (Notification.permission === 'default' && options?.requestPermission) {
    const permission = await Notification.requestPermission();
    if (permission !== 'granted') {
      return false;
    }
  }

  if (Notification.permission !== 'granted') {
    return false;
  }

  try {
    const registration = await navigator.serviceWorker.register('/firebase-messaging-sw.js');
    const messaging = getMessaging(getFirebaseApp());
    const token = await getToken(messaging, {
      vapidKey: FIREBASE_VAPID_KEY,
      serviceWorkerRegistration: registration,
    });
    if (!token) {
      return false;
    }
    const device = await api.registerDevice(token, APP_VERSION);
    registeredDeviceId = device.id;
    return true;
  } catch {
    return false;
  }
}

export function subscribeToForegroundMessages(): () => void {
  if (!isFirebaseConfigured()) {
    return () => undefined;
  }

  let unsubscribe: () => void = () => undefined;
  isSupported()
    .then(supported => {
      if (!supported) {
        return;
      }
      const messaging = getMessaging(getFirebaseApp());
      unsubscribe = onMessage(messaging, payload => {
        const title = payload.notification?.title || 'PayPing';
        const body = payload.notification?.body || 'Bank transaction detected from email';
        if (Notification.permission === 'granted') {
          const transactionId = payload.data?.transactionId;
          const notification = new Notification(title, {
            body,
            icon: '/payping-logo.png',
            data: { transactionId },
          });
          notification.onclick = () => {
            window.focus();
            if (transactionId) {
              window.location.assign(`/transactions/${transactionId}`);
            }
          };
        }
      });
    })
    .catch(() => undefined);

  return () => unsubscribe();
}

export async function deactivateRegisteredDevice(): Promise<void> {
  if (!registeredDeviceId) {
    return;
  }
  const deviceId = registeredDeviceId;
  registeredDeviceId = null;
  try {
    await api.deactivateDevice(deviceId);
  } catch {
    // Sign-out continues even if device deactivation fails.
  }
}
