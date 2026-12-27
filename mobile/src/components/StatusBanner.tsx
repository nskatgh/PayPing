import React from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { colors, radii, spacing } from '../theme';

type Tone = 'info' | 'warning' | 'danger';

type Props = {
  title: string;
  message?: string;
  actionLabel?: string;
  onAction?: () => void;
  tone?: Tone;
};

export function StatusBanner({
  title,
  message,
  actionLabel,
  onAction,
  tone = 'info',
}: Props) {
  return (
    <View
      accessibilityRole="summary"
      style={[
        styles.banner,
        tone === 'warning' ? styles.warning : null,
        tone === 'danger' ? styles.danger : null,
      ]}>
      <Text style={styles.title}>{title}</Text>
      {message ? <Text style={styles.message}>{message}</Text> : null}
      {actionLabel && onAction ? (
        <Pressable
          accessibilityRole="button"
          accessibilityLabel={actionLabel}
          onPress={onAction}
          style={styles.action}>
          <Text style={styles.actionText}>{actionLabel}</Text>
        </Pressable>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  banner: {
    backgroundColor: colors.banner,
    borderRadius: radii.lg,
    borderWidth: 1,
    borderColor: colors.border,
    padding: spacing.lg,
    marginBottom: spacing.md,
  },
  warning: {
    backgroundColor: colors.warningSurface,
    borderColor: '#E6D3A3',
  },
  danger: {
    backgroundColor: colors.dangerSurface,
    borderColor: '#E4B4B4',
  },
  title: { color: colors.text, fontWeight: '700', fontSize: 15 },
  message: { marginTop: spacing.xs, color: colors.muted, lineHeight: 20 },
  action: { marginTop: spacing.sm, alignSelf: 'flex-start' },
  actionText: { color: colors.primaryDark, fontWeight: '700' },
});
