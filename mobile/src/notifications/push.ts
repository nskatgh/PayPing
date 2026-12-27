import { PermissionsAndroid, Platform } from 'react-native';
import {
  AuthorizationStatus,
  getMessaging,
  getToken,
  hasPermission,
  onTokenRefresh,
  requestPermission,
} from '@react-native-firebase/messaging';
import { api } from '../api/client';
import { APP_VERSION } from '../config';

export type NotificationPermissionState = 'allowed' | 'denied' | 'unknown';

let registeredDeviceId: string | null = null;

export function getRegisteredDeviceId(): string | null {
  return registeredDeviceId;
}

async function requestNotificationPermission(): Promise<boolean> {
  if (Platform.OS === 'android' && Platform.Version >= 33) {
    const result = await PermissionsAndroid.request(
      PermissionsAndroid.PERMISSIONS.POST_NOTIFICATIONS,
    );
    if (result !== PermissionsAndroid.RESULTS.GRANTED) {
      return false;
    }
  }

  const messaging = getMessaging();
  const status = await requestPermission(messaging);
  return (
    status === AuthorizationStatus.AUTHORIZED ||
    status === AuthorizationStatus.PROVISIONAL ||
    status === AuthorizationStatus.EPHEMERAL
  );
}

export async function getNotificationPermissionState(): Promise<NotificationPermissionState> {
  try {
    if (Platform.OS === 'android' && Platform.Version >= 33) {
      const granted = await PermissionsAndroid.check(
        PermissionsAndroid.PERMISSIONS.POST_NOTIFICATIONS,
      );
      if (!granted) {
        return 'denied';
      }
    }

    const status = await hasPermission(getMessaging());
    if (
      status === AuthorizationStatus.AUTHORIZED ||
      status === AuthorizationStatus.PROVISIONAL ||
      status === AuthorizationStatus.EPHEMERAL
    ) {
      return 'allowed';
    }
    if (status === AuthorizationStatus.DENIED) {
      return 'denied';
    }
    return 'unknown';
  } catch {
    return 'unknown';
  }
}

export async function registerPushDevice(): Promise<boolean> {
  const granted = await requestNotificationPermission();
  if (!granted && Platform.OS === 'ios') {
    return false;
  }

  try {
    const token = await getToken(getMessaging());
    if (!token) {
      return false;
    }
    const platform = Platform.OS === 'ios' ? 'ios' : 'android';
    const device = await api.registerDevice(platform, token, APP_VERSION);
    registeredDeviceId = device.id;
    return true;
  } catch {
    return false;
  }
}

export function subscribeToTokenRefresh(): () => void {
  return onTokenRefresh(getMessaging(), () => {
    registerPushDevice().catch(() => undefined);
  });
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
