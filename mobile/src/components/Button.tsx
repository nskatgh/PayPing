import React from 'react';
import { Pressable, StyleSheet, Text } from 'react-native';
import { colors, radii } from '../theme';

type ButtonProps = {
  label: string;
  onPress: () => void;
  disabled?: boolean;
  accessibilityLabel?: string;
};

export function PrimaryButton({
  label,
  onPress,
  disabled,
  accessibilityLabel,
}: ButtonProps) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      disabled={disabled}
      onPress={onPress}
      style={[styles.base, styles.primary, disabled ? styles.disabled : null]}>
      <Text style={styles.primaryText}>{label}</Text>
    </Pressable>
  );
}

export function SecondaryButton({
  label,
  onPress,
  disabled,
  accessibilityLabel,
}: ButtonProps) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      disabled={disabled}
      onPress={onPress}
      style={[styles.base, styles.secondary, disabled ? styles.disabled : null]}>
      <Text style={styles.secondaryText}>{label}</Text>
    </Pressable>
  );
}

export function DangerButton({
  label,
  onPress,
  disabled,
  accessibilityLabel,
}: ButtonProps) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      disabled={disabled}
      onPress={onPress}
      style={[styles.base, styles.danger, disabled ? styles.disabled : null]}>
      <Text style={styles.primaryText}>{label}</Text>
    </Pressable>
  );
}

export function TextButton({
  label,
  onPress,
  disabled,
  accessibilityLabel,
  tone = 'primary',
}: ButtonProps & { tone?: 'primary' | 'danger' | 'muted' }) {
  const color =
    tone === 'danger' ? colors.danger : tone === 'muted' ? colors.muted : colors.primary;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={accessibilityLabel ?? label}
      disabled={disabled}
      onPress={onPress}
      style={styles.textButton}>
      <Text style={[styles.textButtonLabel, { color }]}>{label}</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  base: {
    borderRadius: radii.md,
    paddingVertical: 14,
    paddingHorizontal: 16,
    alignItems: 'center',
  },
  primary: { backgroundColor: colors.primary },
  secondary: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
  },
  danger: { backgroundColor: colors.danger },
  disabled: { opacity: 0.65 },
  primaryText: { color: colors.onPrimary, fontSize: 16, fontWeight: '700' },
  secondaryText: { color: colors.primaryDark, fontSize: 16, fontWeight: '700' },
  textButton: { alignItems: 'center', paddingVertical: 10 },
  textButtonLabel: { fontSize: 15, fontWeight: '700' },
});
