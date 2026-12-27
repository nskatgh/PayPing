import React, { useState } from 'react';
import { Clipboard, Linking, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { ApiError, messageFromUnknown } from '../api/errors';
import { ScreenState } from '../components/ScreenState';
import { StatusBanner } from '../components/StatusBanner';
import { SUPPORT_EMAIL } from '../config';
import {
  formatConfidence,
  formatDateTime,
  formatDirection,
  formatEventType,
  formatInr,
  formatStatus,
} from '../format';
import type { RootStackParamList } from '../navigation/types';
import { colors, radii, spacing } from '../theme';

type Props = NativeStackScreenProps<RootStackParamList, 'TransactionDetail'>;

export function TransactionDetailScreen({ route }: Props) {
  const { transactionId } = route.params;
  const [copied, setCopied] = useState(false);
  const detailQuery = useQuery({
    queryKey: ['transaction', transactionId],
    queryFn: () => api.getTransaction(transactionId),
  });

  if (detailQuery.isLoading) {
    return <ScreenState loading title="Loading transaction" />;
  }

  if (detailQuery.isError) {
    const notFound = detailQuery.error instanceof ApiError && detailQuery.error.status === 404;
    return (
      <ScreenState
        title={notFound ? 'Transaction not found' : 'Could not load transaction'}
        message={messageFromUnknown(
          detailQuery.error,
          'PayPing fetches the current record after you open a notification.',
        )}
        actionLabel="Try again"
        onAction={() => detailQuery.refetch()}
      />
    );
  }

  const detail = detailQuery.data;
  if (!detail) {
    return <ScreenState title="Transaction not found" />;
  }

  const amountColor = detail.direction === 'debit' ? colors.debit : colors.credit;
  const extraFields = [
    { label: 'Counterparty', value: detail.counterpartyName },
    { label: 'UPI ID', value: detail.counterpartyUpiId },
    { label: 'Account', value: detail.maskedAccountIdentifier },
    { label: 'Bank', value: detail.bankName },
    { label: 'First detected', value: formatDateTime(detail.firstDetectedAt) },
    { label: 'Confidence', value: formatConfidence(detail.confidence) },
  ].filter(field => Boolean(field.value) && field.value !== 'Date unavailable');

  const copyUtr = () => {
    if (!detail.utrReference) {
      return;
    }
    Clipboard.setString(detail.utrReference);
    setCopied(true);
  };

  const reportIncorrect = () => {
    const subject = encodeURIComponent('PayPing incorrect detection');
    const body = encodeURIComponent(
      `Please review this detected transaction.\n\nTransaction ID: ${detail.id}\nAmount: ${formatInr(detail.amount, detail.currency)}\nDirection: ${formatDirection(detail.direction)}\nStatus: ${formatStatus(detail.status)}\n`,
    );
    Linking.openURL(`mailto:${SUPPORT_EMAIL}?subject=${subject}&body=${body}`).catch(() => undefined);
  };

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.content}>
      <StatusBanner title={detail.provenance || 'Detected from bank email'} />
      <Text style={[styles.amount, { color: amountColor }]}>
        {formatInr(detail.amount, detail.currency)}
      </Text>
      <Text style={styles.meta}>
        {formatDirection(detail.direction)} · {formatStatus(detail.status)}
      </Text>
      <Info label="Date" value={formatDateTime(detail.transactionAt || detail.firstDetectedAt)} />
      {detail.utrReference ? (
        <View style={styles.info}>
          <Text style={styles.infoLabel}>UTR / reference</Text>
          <Text style={styles.infoValue}>{detail.utrReference}</Text>
          <Pressable accessibilityRole="button" accessibilityLabel="Copy UTR" onPress={copyUtr}>
            <Text style={styles.copy}>{copied ? 'Copied' : 'Copy UTR'}</Text>
          </Pressable>
        </View>
      ) : null}
      {extraFields.length > 0 ? <Text style={styles.section}>More details</Text> : null}
      {extraFields.map(field => (
        <Info key={field.label} label={field.label} value={field.value} />
      ))}
      <Text style={styles.section}>Event timeline</Text>
      {detail.events.length === 0 ? (
        <Text style={styles.empty}>No related events are stored for this detection.</Text>
      ) : (
        detail.events.map((event, index) => (
          <View key={event.id} style={styles.event}>
            <Text style={styles.eventIndex}>{index + 1}</Text>
            <View style={styles.eventBody}>
              <Text style={styles.eventTitle}>
                {formatEventType(event.eventType)} · {formatStatus(event.eventStatus)}
              </Text>
              <Text style={styles.eventMeta}>{formatDateTime(event.eventAt || event.createdAt)}</Text>
              {event.amount !== null ? (
                <Text style={styles.eventMeta}>{formatInr(event.amount, detail.currency)}</Text>
              ) : null}
            </View>
          </View>
        ))
      )}
      <Pressable
        accessibilityRole="button"
        accessibilityLabel="Report incorrect detection"
        onPress={reportIncorrect}
        style={styles.report}>
        <Text style={styles.reportText}>Report incorrect detection</Text>
      </Pressable>
    </ScrollView>
  );
}

function Info({ label, value }: { label: string; value: string | null | undefined }) {
  if (!value) {
    return null;
  }
  return (
    <View style={styles.info}>
      <Text style={styles.infoLabel}>{label}</Text>
      <Text style={styles.infoValue}>{value}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.lg, paddingBottom: spacing.xxl },
  amount: { marginTop: spacing.xs, fontSize: 32, fontWeight: '800' },
  meta: { marginTop: spacing.xs, marginBottom: spacing.lg, color: colors.muted, fontSize: 16 },
  info: {
    backgroundColor: colors.surface,
    borderRadius: radii.md,
    padding: spacing.md,
    marginBottom: spacing.sm,
    borderWidth: 1,
    borderColor: colors.border,
  },
  infoLabel: { color: colors.muted, fontSize: 12 },
  infoValue: { marginTop: spacing.xs, color: colors.text, fontSize: 16 },
  copy: { marginTop: spacing.sm, color: colors.primary, fontWeight: '700' },
  section: { marginTop: spacing.lg, marginBottom: spacing.sm, fontSize: 18, fontWeight: '700', color: colors.text },
  empty: { color: colors.muted },
  event: {
    backgroundColor: colors.surface,
    borderRadius: radii.md,
    padding: spacing.md,
    marginBottom: spacing.sm,
    borderWidth: 1,
    borderColor: colors.border,
    flexDirection: 'row',
    gap: spacing.md,
  },
  eventIndex: {
    width: 24,
    height: 24,
    borderRadius: 12,
    textAlign: 'center',
    textAlignVertical: 'center',
    backgroundColor: colors.chip,
    color: colors.primaryDark,
    fontWeight: '700',
    overflow: 'hidden',
  },
  eventBody: { flex: 1 },
  eventTitle: { color: colors.text, fontWeight: '700' },
  eventMeta: { marginTop: spacing.xs, color: colors.muted },
  report: { marginTop: spacing.lg, alignItems: 'center' },
  reportText: { color: colors.primary, fontWeight: '700', fontSize: 16 },
});
