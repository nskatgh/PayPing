import React, { useState } from 'react';
import { Linking, Pressable, ScrollView, StyleSheet, Text } from 'react-native';
import { useSession } from '../auth/SessionProvider';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import {
  APP_VERSION,
  PRIVACY_POLICY_URL,
  SUPPORT_EMAIL,
  TERMS_URL,
} from '../config';
import { colors } from '../theme';

export function SettingsScreen() {
  const { gmail, profile, refreshSession, signOut } = useSession();
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const disconnect = async () => {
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

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.content}>
      <Text style={styles.section}>Account</Text>
      <Text style={styles.value}>{profile?.email || 'Signed in'}</Text>
      <Text style={styles.section}>Gmail</Text>
      <Text style={styles.value}>
        {gmail?.gmailAddress || 'No Gmail account connected'} · {gmail?.status}
      </Text>
      <Pressable
        accessibilityRole="button"
        disabled={busy || gmail?.status === 'disconnected'}
        onPress={disconnect}
        style={styles.button}>
        <Text style={styles.buttonText}>{busy ? 'Disconnecting…' : 'Disconnect Gmail'}</Text>
      </Pressable>
      {message ? <Text style={styles.error}>{message}</Text> : null}
      <Text style={styles.section}>Notifications</Text>
      <Text style={styles.note}>
        PayPing asks for notification permission after sign-in. If you deny it, transaction
        history still works. Preference controls will be added later. Lock-screen text stays
        minimal.
      </Text>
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
      <Text style={styles.note}>
        Account deletion is not available in this release. Contact support if you need data
        removed.
      </Text>
      <Pressable accessibilityRole="button" onPress={() => signOut()} style={styles.secondary}>
        <Text style={styles.secondaryText}>Sign out</Text>
      </Pressable>
    </ScrollView>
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
  buttonText: { color: '#FFFFFF', fontWeight: '700' },
  error: { marginTop: 8, color: colors.danger },
  link: { color: colors.primary, fontWeight: '600', marginBottom: 8, fontSize: 16 },
  secondary: { marginTop: 24, alignItems: 'center' },
  secondaryText: { color: colors.danger, fontWeight: '700', fontSize: 16 },
});
