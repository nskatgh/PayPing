import React from 'react';
import { ScrollView, StyleSheet, Text, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { ApiError, messageFromUnknown } from '../api/errors';
import { ScreenState } from '../components/ScreenState';
import { formatDateTime, formatDirection, formatInr, formatStatus } from '../format';
import type { RootStackParamList } from '../navigation/types';
import { colors } from '../theme';

type Props = NativeStackScreenProps<RootStackParamList, 'TransactionDetail'>;

export function TransactionDetailScreen({ route }: Props) {
  const { transactionId } = route.params;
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

  return (
    <ScrollView style={styles.scroll} contentContainerStyle={styles.content}>
      <Text style={styles.provenance}>{detail.provenance}</Text>
      <Text style={styles.amount}>{formatInr(detail.amount, detail.currency)}</Text>
      <Text style={styles.meta}>
        {formatDirection(detail.direction)} · {formatStatus(detail.status)}
      </Text>
      <Info label="Date" value={formatDateTime(detail.transactionAt || detail.firstDetectedAt)} />
      <Info label="Counterparty" value={detail.counterpartyName} />
      <Info label="UPI ID" value={detail.counterpartyUpiId} />
      <Info label="Account" value={detail.maskedAccountIdentifier} />
      <Info label="Bank" value={detail.bankName} />
      <Info label="UTR / reference" value={detail.utrReference} />
      <Text style={styles.section}>Event timeline</Text>
      {detail.events.length === 0 ? (
        <Text style={styles.empty}>No related events are stored for this detection.</Text>
      ) : (
        detail.events.map(event => (
          <View key={event.id} style={styles.event}>
            <Text style={styles.eventTitle}>
              {formatStatus(event.eventType)} · {formatStatus(event.eventStatus)}
            </Text>
            <Text style={styles.eventMeta}>{formatDateTime(event.eventAt || event.createdAt)}</Text>
            <Text style={styles.eventMeta}>{formatInr(event.amount, detail.currency)}</Text>
          </View>
        ))
      )}
    </ScrollView>
  );
}

function Info({ label, value }: { label: string; value: string | null | undefined }) {
  return (
    <View style={styles.info}>
      <Text style={styles.infoLabel}>{label}</Text>
      <Text style={styles.infoValue}>{value || 'Not available'}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, paddingBottom: 32 },
  provenance: { color: colors.primaryDark, fontWeight: '700' },
  amount: { marginTop: 8, fontSize: 32, fontWeight: '800', color: colors.text },
  meta: { marginTop: 4, marginBottom: 16, color: colors.muted, fontSize: 16 },
  info: {
    backgroundColor: colors.surface,
    borderRadius: 12,
    padding: 12,
    marginBottom: 8,
    borderWidth: 1,
    borderColor: colors.border,
  },
  infoLabel: { color: colors.muted, fontSize: 12 },
  infoValue: { marginTop: 4, color: colors.text, fontSize: 16 },
  section: { marginTop: 16, marginBottom: 8, fontSize: 18, fontWeight: '700', color: colors.text },
  empty: { color: colors.muted },
  event: {
    backgroundColor: colors.surface,
    borderRadius: 12,
    padding: 12,
    marginBottom: 8,
    borderWidth: 1,
    borderColor: colors.border,
  },
  eventTitle: { color: colors.text, fontWeight: '700' },
  eventMeta: { marginTop: 4, color: colors.muted },
});
