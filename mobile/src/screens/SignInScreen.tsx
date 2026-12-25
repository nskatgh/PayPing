import React, { useState } from 'react';
import { Linking, Pressable, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { signInWithGoogle } from '../auth/google';
import { PRIVACY_POLICY_URL, TERMS_URL } from '../config';
import { colors } from '../theme';

export function SignInScreen() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const onSignIn = async () => {
    setBusy(true);
    setError(null);
    try {
      await signInWithGoogle();
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Google sign-in failed.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <SafeAreaView style={styles.safe}>
      <View style={styles.container}>
        <Text style={styles.brand}>PayPing</Text>
        <Text style={styles.title}>UPI activity from bank email</Text>
        <Text style={styles.body}>
          Sign in with Google to use PayPing. This login does not grant Gmail access.
          After sign-in you can connect Gmail so PayPing can detect UPI transactions
          from bank emails.
        </Text>
        <Text style={styles.note}>
          Detected figures are imported from email. They are not bank-verified balances.
        </Text>
        {error ? <Text style={styles.error}>{error}</Text> : null}
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Sign in with Google"
          disabled={busy}
          onPress={onSignIn}
          style={[styles.button, busy ? styles.buttonDisabled : null]}>
          <Text style={styles.buttonText}>{busy ? 'Signing in…' : 'Sign in with Google'}</Text>
        </Pressable>
        <View style={styles.links}>
          <Pressable onPress={() => Linking.openURL(PRIVACY_POLICY_URL)}>
            <Text style={styles.link}>Privacy policy</Text>
          </Pressable>
          <Pressable onPress={() => Linking.openURL(TERMS_URL)}>
            <Text style={styles.link}>Terms of service</Text>
          </Pressable>
        </View>
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safe: { flex: 1, backgroundColor: colors.background },
  container: { flex: 1, padding: 24, justifyContent: 'center' },
  brand: { fontSize: 18, fontWeight: '700', color: colors.primary, marginBottom: 12 },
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
  buttonDisabled: { opacity: 0.7 },
  buttonText: { color: '#FFFFFF', fontSize: 16, fontWeight: '700' },
  links: { marginTop: 20, flexDirection: 'row', gap: 16 },
  link: { color: colors.primary, fontSize: 14, fontWeight: '600' },
});
