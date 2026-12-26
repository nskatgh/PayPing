import React, { useCallback, useEffect, useRef, useState } from 'react';
import { AppState, Linking, Pressable, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { colors } from '../theme';

export function ConnectGmailScreen() {
  const { gmail, refreshSession, signOut } = useSession();
  const [busy, setBusy] = useState(false);
  const [polling, setPolling] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const expiresAtRef = useRef<number | null>(null);
  const reconnect = gmail?.status === 'reconnect_required';

  const checkConnection = useCallback(async () => {
    try {
      const connection = await api.getGmailConnection();
      if (connection.status === 'connected') {
        await refreshSession();
        setPolling(false);
        return true;
      }
    } catch (caught) {
      setError(messageFromUnknown(caught, 'Could not check Gmail connection.'));
    }
    return false;
  }, [refreshSession]);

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
    <SafeAreaView style={styles.safe}>
      <View style={styles.container}>
        <Text style={styles.title}>{reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}</Text>
        <Text style={styles.body}>
          PayPing reads bank emails in Gmail to detect UPI activity. Access is
          read-only (`gmail.readonly`). PayPing does not send mail and does not store
          Gmail refresh tokens on this device.
        </Text>
        <Text style={styles.note}>
          Google opens in the system browser. After you finish, return to PayPing.
        </Text>
        {gmail?.gmailAddress ? (
          <Text style={styles.note}>Last connected account: {gmail.gmailAddress}</Text>
        ) : null}
        {polling ? (
          <Text style={styles.note}>Waiting for Gmail connection to complete…</Text>
        ) : null}
        {error ? <Text style={styles.error}>{error}</Text> : null}
        <Pressable
          accessibilityRole="button"
          accessibilityLabel={reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}
          disabled={busy}
          onPress={onConnect}
          style={styles.button}>
          <Text style={styles.buttonText}>
            {busy ? 'Opening Google…' : reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}
          </Text>
        </Pressable>
        <Pressable accessibilityRole="button" onPress={() => signOut()} style={styles.secondary}>
          <Text style={styles.secondaryText}>Sign out</Text>
        </Pressable>
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safe: { flex: 1, backgroundColor: colors.background },
  container: { flex: 1, padding: 24, justifyContent: 'center' },
  title: { fontSize: 28, fontWeight: '800', color: colors.text, marginBottom: 12 },
  body: { fontSize: 16, lineHeight: 24, color: colors.text },
  note: { marginTop: 12, fontSize: 14, lineHeight: 20, color: colors.muted },
  error: { marginTop: 16, color: colors.danger, fontSize: 14 },
  button: {
    marginTop: 24,
    backgroundColor: colors.primary,
    borderRadius: 12,
    paddingVertical: 14,
    alignItems: 'center',
  },
  buttonText: { color: '#FFFFFF', fontSize: 16, fontWeight: '700' },
  secondary: { marginTop: 16, alignItems: 'center' },
  secondaryText: { color: colors.primary, fontSize: 15, fontWeight: '600' },
});
