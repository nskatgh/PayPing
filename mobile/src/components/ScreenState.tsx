import React from 'react';
import { ActivityIndicator, Image, StyleSheet, Text, View } from 'react-native';
import { colors, spacing } from '../theme';
import { PrimaryButton } from './Button';

const logo = require('../assets/logo.png');

type Props = {
  title?: string;
  message?: string;
  actionLabel?: string;
  onAction?: () => void;
  loading?: boolean;
  brand?: boolean;
};

export function ScreenState({
  title,
  message,
  actionLabel,
  onAction,
  loading,
  brand,
}: Props) {
  return (
    <View style={styles.container} accessibilityRole="summary">
      {brand ? (
        <Image
          source={logo}
          style={styles.logo}
          resizeMode="contain"
          accessibilityLabel="PayPing"
          accessibilityIgnoresInvertColors
        />
      ) : null}
      {loading ? <ActivityIndicator size="large" color={colors.primary} /> : null}
      {title ? <Text style={styles.title}>{title}</Text> : null}
      {message ? <Text style={styles.message}>{message}</Text> : null}
      {actionLabel && onAction ? (
        <View style={styles.action}>
          <PrimaryButton label={actionLabel} onPress={onAction} />
        </View>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: spacing.xl,
    backgroundColor: colors.background,
  },
  logo: {
    width: 88,
    height: 88,
    marginBottom: spacing.lg,
  },
  title: {
    marginTop: spacing.md,
    fontSize: 20,
    fontWeight: '700',
    color: colors.text,
    textAlign: 'center',
  },
  message: {
    marginTop: spacing.sm,
    fontSize: 16,
    lineHeight: 22,
    color: colors.muted,
    textAlign: 'center',
  },
  action: {
    marginTop: spacing.lg,
    alignSelf: 'stretch',
  },
});
