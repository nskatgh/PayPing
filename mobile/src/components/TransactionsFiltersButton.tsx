import React from 'react';
import { Pressable, StyleSheet, Text } from 'react-native';
import { colors, radii, spacing } from '../theme';

type Props = {
  onPress: () => void;
};

export function TransactionsFiltersButton({ onPress }: Props) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel="Open filters"
      onPress={onPress}
      style={styles.button}>
      <Text style={styles.label}>Filters</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  button: {
    marginRight: spacing.md,
    backgroundColor: colors.primary,
    borderRadius: radii.pill,
    paddingHorizontal: spacing.md,
    paddingVertical: 6,
  },
  label: { color: colors.onPrimary, fontWeight: '700', fontSize: 13 },
});
