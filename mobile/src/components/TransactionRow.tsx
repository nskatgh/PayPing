import React from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import type { TransactionListItem } from '../api/types';
import { formatDateTime, formatDirection, formatInr, formatStatus } from '../format';
import { colors, radii, spacing } from '../theme';

type Props = {
  item: TransactionListItem;
  onPress: () => void;
};

export function TransactionRow({ item, onPress }: Props) {
  const amountColor = item.direction === 'debit' ? colors.debit : colors.credit;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={`${formatDirection(item.direction)} ${formatInr(item.amount, item.currency)}`}
      onPress={onPress}
      style={styles.row}>
      <View style={styles.main}>
        <Text style={styles.title}>
          {item.counterpartyName || item.bankName || 'Bank activity'}
        </Text>
        <Text style={styles.meta}>
          {formatDirection(item.direction)} · {formatStatus(item.status)}
          {item.bankName ? ` · ${item.bankName}` : ''}
        </Text>
        <Text style={styles.meta}>{formatDateTime(item.transactionAt || item.firstDetectedAt)}</Text>
        <Text style={styles.provenance}>{item.provenance}</Text>
      </View>
      <Text style={[styles.amount, { color: amountColor }]}>
        {formatInr(item.amount, item.currency)}
      </Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  row: {
    backgroundColor: colors.surface,
    borderRadius: radii.lg,
    padding: spacing.lg,
    marginBottom: spacing.md,
    borderWidth: 1,
    borderColor: colors.border,
    flexDirection: 'row',
    justifyContent: 'space-between',
    gap: spacing.md,
  },
  main: {
    flex: 1,
  },
  title: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.text,
  },
  meta: {
    marginTop: spacing.xs,
    fontSize: 13,
    color: colors.muted,
  },
  provenance: {
    marginTop: spacing.sm,
    fontSize: 12,
    color: colors.primaryDark,
  },
  amount: {
    fontSize: 16,
    fontWeight: '700',
  },
});
