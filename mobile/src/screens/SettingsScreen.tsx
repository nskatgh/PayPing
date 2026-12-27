import React, { useCallback, useEffect, useState } from 'react';
import { Alert, Linking, Pressable, ScrollView, StyleSheet, Switch, Text, View } from 'react-native';
import { useSession } from '../auth/SessionProvider';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import type { NotificationPreferences } from '../api/types';
import {
  APP_VERSION,
  PRIVACY_POLICY_URL,
  SUPPORT_EMAIL,
  TERMS_URL,
} from '../config';
import { colors } from '../theme';

const defaultPreferences: NotificationPreferences = {
  notifyCredits: true,
  notifyDebits: true,
  notifyStatusUpdates: true,
};

export function SettingsScreen() {
  const { gmail, profile, refreshSession, signOut } = useSession();
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [preferences, setPreferences] = useState<NotificationPreferences>(defaultPreferences);

  const loadPreferences = useCallback(async () => {
    try {
      const next = await api.getNotificationPreferences();
      setPreferences(next);
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not load notification preferences.'));
    }
  }, []);

  useEffect(() => {
    loadPreferences().catch(() => undefined);
  }, [loadPreferences]);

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
    try {
      const saved = await api.updateNotificationPreferences(next);
      setPreferences(saved);
    } catch (error) {
      setPreferences(preferences);
      setMessage(messageFromUnknown(error, 'Could not update notification preferences.'));
    }
  };

  const deleteAccount = () => {
    Alert.alert(
      'Delete account and data?',
      'This permanently removes your PayPing account, Gmail connection, detected transactions, devices, and queued notifications. This cannot be undone.',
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

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.content}>
      <Text style={styles.section}>Account</Text>
      <Text style={styles.value}>{profile?.email || 'Signed in'}</Text>
      <Text style={styles.section}>Gmail</Text>
      <Text style={styles.value}>
        {gmail?.gmailAddress || 'No Gmail account connected'} · {gmail?.status}
      </Text>
      <Text style={styles.note}>
        Disconnect stops new Gmail reads. Detected transactions remain until you delete the account.
      </Text>
      <Pressable
        accessibilityRole="button"
        disabled={busy || gmail?.status === 'disconnected'}
        onPress={disconnect}
        style={styles.button}>
        <Text style={styles.buttonText}>{busy ? 'Working…' : 'Disconnect Gmail'}</Text>
      </Pressable>
      {message ? <Text style={styles.error}>{message}</Text> : null}
      <Text style={styles.section}>Notifications</Text>
      <Text style={styles.note}>
        PayPing asks for notification permission after sign-in. If you deny it, transaction history still
        works. Lock-screen text stays minimal.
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
      <Text style={styles.section}>Legal</Text>
      <Pressable onPress={() => Linking.openURL(PRIVACY_POLICY_URL)}>
        <Text style={styles.link}>Privacy policy</Text>
      </Pressable>
      <Pressable onPress={() => Linking.openURL(TERMS_URL)}>
        <Text style={styles.link}>Terms of service</Text>
      </Pressable>
      <Text style={styles.section}>Support</Text>
      <Pressable onPress={() => Linking.openURL(`mailto:${SUPPORT_EMAIL}`)}>
        <Text style={styles.link}>{SUPPORT_EMAIL}</Text>
      </Pressable>
      <Text style={styles.note}>App version {APP_VERSION}</Text>
      <Pressable
        accessibilityRole="button"
        disabled={busy}
        onPress={deleteAccount}
        style={styles.dangerButton}>
        <Text style={styles.buttonText}>{busy ? 'Working…' : 'Delete account and data'}</Text>
      </Pressable>
      <Text style={styles.note}>
        Deletion disconnects Gmail, cancels queued notifications, and removes stored PayPing data.
      </Text>
      <Pressable accessibilityRole="button" onPress={() => signOut()} style={styles.secondary}>
        <Text style={styles.secondaryText}>Sign out</Text>
      </Pressable>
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
  content: { padding: 16, paddingBottom: 32 },
  section: { marginTop: 16, marginBottom: 6, color: colors.muted, fontWeight: '700' },
  value: { color: colors.text, fontSize: 16 },
  note: { color: colors.muted, lineHeight: 20, marginTop: 6 },
  button: {
    marginTop: 12,
    backgroundColor: colors.primary,
    borderRadius: 12,
    paddingVertical: 12,
    alignItems: 'center',
  },
  dangerButton: {
    marginTop: 16,
    backgroundColor: colors.danger,
    borderRadius: 12,
    paddingVertical: 12,
    alignItems: 'center',
  },
  buttonText: { color: '#FFFFFF', fontWeight: '700' },
  error: { marginTop: 8, color: colors.danger },
  link: { color: colors.primary, fontWeight: '600', marginBottom: 8, fontSize: 16 },
  secondary: { marginTop: 24, alignItems: 'center' },
  secondaryText: { color: colors.danger, fontWeight: '700', fontSize: 16 },
  preferenceRow: {
    marginTop: 12,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 12,
  },
  preferenceLabel: { color: colors.text, flex: 1, fontSize: 16 },
});
