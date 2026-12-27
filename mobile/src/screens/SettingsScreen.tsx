import React, { useCallback, useEffect, useState } from 'react';
import {
  Alert,
  AppState,
  Linking,
  Pressable,
  ScrollView,
  StyleSheet,
  Switch,
  Text,
  View,
} from 'react-native';
import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useSession } from '../auth/SessionProvider';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import type { NotificationPreferences } from '../api/types';
import { DangerButton, PrimaryButton, SecondaryButton, TextButton } from '../components/Button';
import { SectionCard } from '../components/SectionCard';
import { StatusBanner } from '../components/StatusBanner';
import {
  APP_VERSION,
  PRIVACY_POLICY_URL,
  SUPPORT_EMAIL,
  TERMS_URL,
} from '../config';
import { formatGmailStatus } from '../format';
import type { RootStackParamList } from '../navigation/types';
import {
  getNotificationPermissionState,
  type NotificationPermissionState,
} from '../notifications/push';
import { colors, radii, spacing } from '../theme';

const defaultPreferences: NotificationPreferences = {
  notifyCredits: true,
  notifyDebits: true,
  notifyStatusUpdates: true,
};

export function SettingsScreen() {
  const navigation = useNavigation<NativeStackNavigationProp<RootStackParamList>>();
  const { gmail, profile, refreshSession, signOut } = useSession();
  const [message, setMessage] = useState<string | null>(null);
  const [saved, setSaved] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [preferences, setPreferences] = useState<NotificationPreferences>(defaultPreferences);
  const [permission, setPermission] = useState<NotificationPermissionState>('unknown');

  const loadPreferences = useCallback(async () => {
    try {
      const next = await api.getNotificationPreferences();
      setPreferences(next);
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not load notification preferences.'));
    }
  }, []);

  const loadPermission = useCallback(async () => {
    setPermission(await getNotificationPermissionState());
  }, []);

  useEffect(() => {
    loadPreferences().catch(() => undefined);
    loadPermission().catch(() => undefined);
    const subscription = AppState.addEventListener('change', state => {
      if (state === 'active') {
        loadPermission().catch(() => undefined);
      }
    });
    return () => subscription.remove();
  }, [loadPermission, loadPreferences]);

  const disconnect = () => {
    Alert.alert(
      'Disconnect Gmail?',
      'PayPing will stop reading new bank emails. Already detected transactions stay in the app until you delete the account.',
      [
        { text: 'Cancel', style: 'cancel' },
        {
          text: 'Disconnect',
          style: 'destructive',
          onPress: () => {
            disconnectConfirmed().catch(() => undefined);
          },
        },
      ],
    );
  };

  const disconnectConfirmed = async () => {
    setBusy(true);
    setMessage(null);
    try {
      await api.disconnectGmail();
      await refreshSession();
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not disconnect Gmail.'));
    } finally {
      setBusy(false);
    }
  };

  const updatePreference = async (patch: Partial<NotificationPreferences>) => {
    const next = { ...preferences, ...patch };
    setPreferences(next);
    setMessage(null);
    setSaved(null);
    try {
      const savedPreferences = await api.updateNotificationPreferences(next);
      setPreferences(savedPreferences);
      setSaved('Saved');
    } catch (error) {
      setPreferences(preferences);
      setMessage(messageFromUnknown(error, 'Could not update notification preferences.'));
    }
  };

  const deleteAccount = () => {
    Alert.alert(
      'Delete account and data?',
      'This permanently removes your PayPing account, Gmail connection, detected transactions, devices, and queued notifications.',
      [
        { text: 'Cancel', style: 'cancel' },
        {
          text: 'Continue',
          style: 'destructive',
          onPress: () => {
            Alert.alert(
              'Delete permanently?',
              'This cannot be undone. PayPing will disconnect Gmail and remove stored data.',
              [
                { text: 'Cancel', style: 'cancel' },
                {
                  text: 'Delete',
                  style: 'destructive',
                  onPress: () => {
                    deleteAccountConfirmed().catch(() => undefined);
                  },
                },
              ],
            );
          },
        },
      ],
    );
  };

  const deleteAccountConfirmed = async () => {
    setBusy(true);
    setMessage(null);
    try {
      await api.deleteAccount();
      await signOut();
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not delete the account.'));
      setBusy(false);
    }
  };

  const permissionLabel =
    permission === 'allowed'
      ? 'Notifications are allowed on this device.'
      : permission === 'denied'
        ? 'Notifications are off. Transaction history still works.'
        : 'Notification permission has not been confirmed yet.';

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.content}>
      <SectionCard title="Account">
        <Text style={styles.value}>{profile?.email || 'Signed in'}</Text>
      </SectionCard>

      <SectionCard title="Gmail">
        <Text style={styles.value}>{gmail?.gmailAddress || 'No Gmail account connected'}</Text>
        <View style={styles.badge}>
          <Text style={styles.badgeText}>{formatGmailStatus(gmail?.status)}</Text>
        </View>
        <Text style={styles.note}>
          Disconnect stops new Gmail reads. Detected transactions remain until you delete the account.
        </Text>
        {gmail?.status === 'connected' ? (
          <View style={styles.action}>
            <PrimaryButton
              label={busy ? 'Working…' : 'Disconnect Gmail'}
              disabled={busy}
              onPress={disconnect}
            />
          </View>
        ) : (
          <View style={styles.action}>
            <StatusBanner
              title={
                gmail?.status === 'reconnect_required'
                  ? 'Reconnect needed'
                  : 'History is still available'
              }
              message="Already detected transactions stay in PayPing. Reconnect to resume reading new bank emails."
            />
            <PrimaryButton
              label="Reconnect Gmail"
              onPress={() => navigation.navigate('ConnectGmail')}
            />
          </View>
        )}
      </SectionCard>

      <SectionCard title="Notifications">
        <Text style={styles.note}>{permissionLabel}</Text>
        {permission !== 'allowed' ? (
          <Pressable
            accessibilityRole="button"
            onPress={() => Linking.openSettings().catch(() => undefined)}>
            <Text style={styles.link}>Open system settings</Text>
          </Pressable>
        ) : null}
        <Text style={styles.note}>
          PayPing asks for notification permission after sign-in. Lock-screen text stays minimal.
        </Text>
        <PreferenceRow
          label="Credit detections"
          value={preferences.notifyCredits}
          onValueChange={value => {
            updatePreference({ notifyCredits: value }).catch(() => undefined);
          }}
        />
        <PreferenceRow
          label="Debit detections"
          value={preferences.notifyDebits}
          onValueChange={value => {
            updatePreference({ notifyDebits: value }).catch(() => undefined);
          }}
        />
        <PreferenceRow
          label="Failed, pending, refund, and reversal alerts"
          value={preferences.notifyStatusUpdates}
          onValueChange={value => {
            updatePreference({ notifyStatusUpdates: value }).catch(() => undefined);
          }}
        />
        {saved ? <Text style={styles.saved}>{saved}</Text> : null}
      </SectionCard>

      <SectionCard title="Privacy">
        <Pressable onPress={() => Linking.openURL(PRIVACY_POLICY_URL)}>
          <Text style={styles.link}>Privacy policy</Text>
        </Pressable>
        <Pressable onPress={() => Linking.openURL(TERMS_URL)}>
          <Text style={styles.link}>Terms of service</Text>
        </Pressable>
        <Pressable onPress={() => Linking.openURL(`mailto:${SUPPORT_EMAIL}`)}>
          <Text style={styles.link}>{SUPPORT_EMAIL}</Text>
        </Pressable>
        <Text style={styles.note}>App version {APP_VERSION}</Text>
      </SectionCard>

      {message ? <Text style={styles.error}>{message}</Text> : null}

      <SectionCard title="Danger zone">
        <Text style={styles.note}>
          Deletion disconnects Gmail, cancels queued notifications, and removes stored PayPing data.
        </Text>
        <View style={styles.action}>
          <DangerButton
            label={busy ? 'Working…' : 'Delete account and data'}
            disabled={busy}
            onPress={deleteAccount}
          />
        </View>
      </SectionCard>

      <SecondaryButton label="Sign out" disabled={busy} onPress={() => signOut()} />
      <TextButton
        label="Need help?"
        tone="muted"
        onPress={() => Linking.openURL(`mailto:${SUPPORT_EMAIL}`)}
      />
    </ScrollView>
  );
}

function PreferenceRow({
  label,
  value,
  onValueChange,
}: {
  label: string;
  value: boolean;
  onValueChange: (value: boolean) => void;
}) {
  return (
    <View style={styles.preferenceRow}>
      <Text style={styles.preferenceLabel}>{label}</Text>
      <Switch
        accessibilityLabel={label}
        value={value}
        onValueChange={onValueChange}
        trackColor={{ false: colors.border, true: colors.primary }}
      />
    </View>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.lg, paddingBottom: spacing.xxl },
  value: { color: colors.text, fontSize: 16, fontWeight: '700' },
  note: { color: colors.muted, lineHeight: 20, marginTop: spacing.sm },
  action: { marginTop: spacing.md },
  error: { marginBottom: spacing.md, color: colors.danger },
  saved: { marginTop: spacing.sm, color: colors.primaryDark, fontWeight: '700' },
  link: { color: colors.primary, fontWeight: '600', marginTop: spacing.sm, fontSize: 16 },
  badge: {
    alignSelf: 'flex-start',
    marginTop: spacing.sm,
    backgroundColor: colors.chip,
    borderRadius: radii.pill,
    paddingHorizontal: spacing.md,
    paddingVertical: spacing.xs,
  },
  badgeText: { color: colors.primaryDark, fontWeight: '700' },
  preferenceRow: {
    marginTop: spacing.md,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: spacing.md,
  },
  preferenceLabel: { color: colors.text, flex: 1, fontSize: 16 },
});
