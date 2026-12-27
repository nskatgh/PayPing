import React, { useState } from 'react';
import { Linking, Pressable, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { signInWithGoogle } from '../auth/google';
import { PrimaryButton } from '../components/Button';
import {
  PRIVACY_POLICY_URL,
  SUPPORT_EMAIL,
  TERMS_URL,
} from '../config';
import { SUPPORTED_BANK_NAMES } from '../filters';
import { colors, spacing } from '../theme';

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
        <Text style={styles.title}>Bank activity from email</Text>
        <Text style={styles.body}>
          PayPing detects credits, debits, and status changes from bank alerts in Gmail.
        </Text>
        <View style={styles.points}>
          <Text style={styles.point}>Detects activity from supported bank emails.</Text>
          <Text style={styles.point}>Does not move money or show bank balances.</Text>
          <Text style={styles.point}>
            App sign-in is separate from Gmail access. You connect Gmail after login.
          </Text>
        </View>
        <Text style={styles.note}>
          Supported banks for now: {SUPPORTED_BANK_NAMES}. Detected figures are imported from
          email. They are not bank-verified balances.
        </Text>
        {error ? <Text style={styles.error}>{error}</Text> : null}
        <View style={styles.button}>
          <PrimaryButton
            label={busy ? 'Signing in…' : 'Sign in with Google'}
            accessibilityLabel="Sign in with Google"
            disabled={busy}
            onPress={onSignIn}
          />
        </View>
        <View style={styles.links}>
          <Pressable
            accessibilityRole="link"
            onPress={() => Linking.openURL(PRIVACY_POLICY_URL)}>
            <Text style={styles.link}>Privacy policy</Text>
          </Pressable>
          <Pressable accessibilityRole="link" onPress={() => Linking.openURL(TERMS_URL)}>
            <Text style={styles.link}>Terms of service</Text>
          </Pressable>
          <Pressable
            accessibilityRole="link"
            onPress={() => Linking.openURL(`mailto:${SUPPORT_EMAIL}`)}>
            <Text style={styles.link}>Support</Text>
          </Pressable>
        </View>
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safe: { flex: 1, backgroundColor: colors.background },
  container: { flex: 1, padding: spacing.xl, justifyContent: 'center' },
  brand: { fontSize: 18, fontWeight: '800', color: colors.primary, marginBottom: spacing.md },
  title: { fontSize: 28, fontWeight: '800', color: colors.text, marginBottom: spacing.md },
  body: { fontSize: 16, lineHeight: 24, color: colors.text },
  points: { marginTop: spacing.lg, gap: spacing.sm },
  point: { fontSize: 15, lineHeight: 22, color: colors.text },
  note: { marginTop: spacing.md, fontSize: 14, lineHeight: 20, color: colors.muted },
  error: { marginTop: spacing.lg, color: colors.danger, fontSize: 14 },
  button: { marginTop: spacing.xl },
  links: { marginTop: spacing.lg, flexDirection: 'row', flexWrap: 'wrap', gap: spacing.lg },
  link: { color: colors.primary, fontSize: 14, fontWeight: '600' },
});
