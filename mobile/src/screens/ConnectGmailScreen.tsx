import React, { useCallback, useEffect, useRef, useState } from 'react';
import { AppState, Linking, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { PrimaryButton, TextButton } from '../components/Button';
import { StatusBanner } from '../components/StatusBanner';
import { SUPPORTED_BANK_NAMES } from '../filters';
import type { RootStackParamList } from '../navigation/types';
import { colors, radii, spacing } from '../theme';

type Props = NativeStackScreenProps<RootStackParamList, 'ConnectGmail'>;

export function ConnectGmailScreen({ navigation }: Props) {
  const { gmail, refreshSession, signOut } = useSession();
  const [busy, setBusy] = useState(false);
  const [polling, setPolling] = useState(false);
  const [consented, setConsented] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const expiresAtRef = useRef<number | null>(null);
  const reconnect = gmail?.status === 'reconnect_required' || Boolean(gmail?.gmailAddress);
  const previouslyDisconnected = gmail?.status === 'disconnected' && Boolean(gmail.gmailAddress);

  const goToApp = useCallback(() => {
    navigation.reset({
      index: 0,
      routes: [{ name: 'Main' }],
    });
  }, [navigation]);

  const checkConnection = useCallback(async () => {
    try {
      const connection = await api.getGmailConnection();
      if (connection.status === 'connected') {
        await refreshSession();
        setPolling(false);
        goToApp();
        return true;
      }
    } catch (caught) {
      setError(messageFromUnknown(caught, 'Could not check Gmail connection.'));
    }
    return false;
  }, [goToApp, refreshSession]);

  useEffect(() => {
    const subscription = AppState.addEventListener('change', state => {
      if (state === 'active') {
        checkConnection().catch(() => undefined);
      }
    });
    return () => subscription.remove();
  }, [checkConnection]);

  useEffect(() => {
    if (!polling) {
      return undefined;
    }

    const timer = setInterval(() => {
      if (expiresAtRef.current && Date.now() > expiresAtRef.current) {
        setPolling(false);
        setError('The Gmail connect session expired. Try connecting again.');
        return;
      }
      checkConnection().catch(() => undefined);
    }, 2500);

    return () => clearInterval(timer);
  }, [checkConnection, polling]);

  const onConnect = async () => {
    setBusy(true);
    setError(null);
    try {
      const session = await api.createGmailConnectSession();
      expiresAtRef.current = new Date(session.expiresAt).getTime();
      const authorizationUrl = session.authorizationUrl?.trim();
      if (!authorizationUrl || !authorizationUrl.startsWith('https://')) {
        throw new Error('Gmail authorization is not available.');
      }
      // Android 11+ package visibility makes canOpenURL return false for https
      // links even when the system browser can open them.
      await Linking.openURL(authorizationUrl);
      setPolling(true);
    } catch (caught) {
      setError(messageFromUnknown(caught, 'Could not start Gmail connection.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.container}>
      <Text style={styles.title}>{reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}</Text>
      <Text style={styles.body}>
        Choose the Gmail account that receives the bank alerts. It can be the same as your PayPing
        sign-in account, or a different Gmail account. Access is read-only. PayPing does not send
        mail, and Gmail refresh tokens stay on the server.
      </Text>
      <View style={styles.checklist}>
        <Text style={styles.item}>Google will ask you to pick the Gmail account to connect.</Text>
        <Text style={styles.item}>Reads alert emails from {SUPPORTED_BANK_NAMES}.</Text>
        <Text style={styles.item}>Does not send, delete, or change mail.</Text>
        <Text style={styles.item}>Does not store Gmail refresh tokens on this device.</Text>
      </View>
      {gmail?.gmailAddress ? (
        <Text style={styles.note}>Last connected account: {gmail.gmailAddress}</Text>
      ) : null}
      {previouslyDisconnected ? (
        <StatusBanner
          title="Gmail is disconnected"
          message="Already detected transactions stay in PayPing until you delete the account."
        />
      ) : null}
      {gmail?.status === 'reconnect_required' ? (
        <StatusBanner
          tone="warning"
          title="Reconnect needed"
          message="Google access expired or was revoked. Reconnect to resume reading new bank emails."
        />
      ) : null}
      {polling ? (
        <StatusBanner
          title="Waiting for Google"
          message="Finish Gmail access in the system browser, then return to PayPing."
        />
      ) : null}
      {error ? (
        <StatusBanner
          tone="danger"
          title="Could not connect Gmail"
          message={error}
          actionLabel="Try again"
          onAction={() => {
            onConnect().catch(() => undefined);
          }}
        />
      ) : null}
      <Pressable
        accessibilityRole="checkbox"
        accessibilityState={{ checked: consented }}
        accessibilityLabel="I understand PayPing will read bank emails in the Gmail account I choose"
        onPress={() => setConsented(value => !value)}
        style={styles.consent}>
        <View style={[styles.box, consented ? styles.boxChecked : null]}>
          {consented ? <Text style={styles.check}>✓</Text> : null}
        </View>
        <Text style={styles.consentText}>
          I understand PayPing will read bank emails in the Gmail account I choose.
        </Text>
      </Pressable>
      <PrimaryButton
        label={
          busy ? 'Opening Google…' : reconnect ? 'Reconnect Gmail' : 'Connect Gmail'
        }
        disabled={busy || polling || !consented}
        onPress={onConnect}
      />
      {gmail?.gmailAddress ? (
        <View style={styles.secondary}>
          <TextButton label="View detected transactions" onPress={goToApp} />
        </View>
      ) : null}
      <TextButton label="Sign out" tone="muted" onPress={() => signOut()} />
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  container: { padding: spacing.xl, paddingBottom: spacing.xxl },
  title: { fontSize: 28, fontWeight: '800', color: colors.text, marginBottom: spacing.md },
  body: { fontSize: 16, lineHeight: 24, color: colors.text },
  checklist: {
    marginTop: spacing.lg,
    backgroundColor: colors.surface,
    borderRadius: radii.lg,
    borderWidth: 1,
    borderColor: colors.border,
    padding: spacing.lg,
    gap: spacing.sm,
    marginBottom: spacing.md,
  },
  item: { color: colors.text, lineHeight: 22 },
  note: { marginBottom: spacing.md, fontSize: 14, lineHeight: 20, color: colors.muted },
  consent: {
    flexDirection: 'row',
    gap: spacing.md,
    alignItems: 'flex-start',
    marginBottom: spacing.lg,
    marginTop: spacing.sm,
  },
  box: {
    width: 22,
    height: 22,
    borderRadius: 6,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.surface,
    alignItems: 'center',
    justifyContent: 'center',
    marginTop: 2,
  },
  boxChecked: { backgroundColor: colors.primary, borderColor: colors.primary },
  check: { color: colors.onPrimary, fontWeight: '800', fontSize: 14 },
  consentText: { flex: 1, color: colors.text, lineHeight: 22 },
  secondary: { marginTop: spacing.sm },
});
