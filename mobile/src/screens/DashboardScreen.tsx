import React, { useMemo, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useNavigation } from '@react-navigation/native';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { ScreenState } from '../components/ScreenState';
import { TransactionRow } from '../components/TransactionRow';
import { daysAgoIso, formatInr } from '../format';
import type { RootStackParamList } from '../navigation/types';
import { colors } from '../theme';

const PERIODS = [
  { label: '7 days', days: 7 },
  { label: '30 days', days: 30 },
  { label: '90 days', days: 90 },
];

export function DashboardScreen() {
  const navigation = useNavigation<NativeStackNavigationProp<RootStackParamList>>();
  const { gmail } = useSession();
  const [days, setDays] = useState(30);
  const range = useMemo(() => daysAgoIso(days), [days]);

  const summaryQuery = useQuery({
    queryKey: ['dashboard', range.from, range.to],
    queryFn: () => api.getDashboardSummary(range.from, range.to),
  });
  const recentQuery = useQuery({
    queryKey: ['transactions', 'recent'],
    queryFn: () => api.listTransactions({ limit: 5 }),
  });

  if (summaryQuery.isLoading && recentQuery.isLoading) {
    return <ScreenState loading title="Loading dashboard" message="Fetching detected totals." />;
  }

  if (summaryQuery.isError) {
    return (
      <ScreenState
        title="Dashboard unavailable"
        message={messageFromUnknown(summaryQuery.error, 'Could not load detected totals.')}
        actionLabel="Try again"
        onAction={() => {
          summaryQuery.refetch();
          recentQuery.refetch();
        }}
      />
    );
  }

  const summary = summaryQuery.data;

  return (
    <ScrollView
      style={styles.scroll}
      contentContainerStyle={styles.content}
      refreshControl={
        <RefreshControl
          refreshing={summaryQuery.isRefetching || recentQuery.isRefetching}
          onRefresh={() => {
            summaryQuery.refetch();
            recentQuery.refetch();
          }}
        />
      }>
      <Text style={styles.kicker}>Detected from bank email</Text>
      <Text style={styles.status}>
        Gmail: {gmail?.status === 'connected' ? gmail.gmailAddress || 'Connected' : gmail?.status}
      </Text>
      <View style={styles.periodRow}>
        {PERIODS.map(period => (
          <Pressable
            key={period.days}
            onPress={() => setDays(period.days)}
            style={[styles.chip, days === period.days ? styles.chipActive : null]}>
            <Text style={[styles.chipText, days === period.days ? styles.chipTextActive : null]}>
              {period.label}
            </Text>
          </Pressable>
        ))}
      </View>
      <View style={styles.cardRow}>
        <View style={styles.card}>
          <Text style={styles.cardLabel}>Detected credits</Text>
          <Text style={styles.credit}>{formatInr(summary?.detectedCreditTotal ?? 0)}</Text>
          <Text style={styles.cardMeta}>{summary?.detectedCreditCount ?? 0} items</Text>
        </View>
        <View style={styles.card}>
          <Text style={styles.cardLabel}>Detected debits</Text>
          <Text style={styles.debit}>{formatInr(summary?.detectedDebitTotal ?? 0)}</Text>
          <Text style={styles.cardMeta}>{summary?.detectedDebitCount ?? 0} items</Text>
        </View>
      </View>
      <Text style={styles.disclaimer}>
        {summary?.description ||
          'Totals of detected transactions imported from bank email. These are not account balances.'}
      </Text>
      <Text style={styles.section}>Recent detections</Text>
      {recentQuery.isError ? (
        <Text style={styles.empty}>
          {messageFromUnknown(recentQuery.error, 'Could not load recent transactions.')}
        </Text>
      ) : null}
      {recentQuery.data?.items.length === 0 ? (
        <Text style={styles.empty}>
          No UPI activity has been detected from bank email yet.
        </Text>
      ) : null}
      {recentQuery.data?.items.map(item => (
        <TransactionRow
          key={item.id}
          item={item}
          onPress={() => navigation.navigate('TransactionDetail', { transactionId: item.id })}
        />
      ))}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  content: { padding: 16, paddingBottom: 32 },
  kicker: { color: colors.primaryDark, fontWeight: '700', marginBottom: 4 },
  status: { color: colors.muted, marginBottom: 12 },
  periodRow: { flexDirection: 'row', gap: 8, marginBottom: 16 },
  chip: {
    borderRadius: 999,
    borderWidth: 1,
    borderColor: colors.border,
    paddingHorizontal: 12,
    paddingVertical: 8,
    backgroundColor: colors.surface,
  },
  chipActive: { backgroundColor: colors.chip, borderColor: colors.primary },
  chipText: { color: colors.muted, fontWeight: '600' },
  chipTextActive: { color: colors.primaryDark },
  cardRow: { flexDirection: 'row', gap: 12 },
  card: {
    flex: 1,
    backgroundColor: colors.surface,
    borderRadius: 14,
    padding: 14,
    borderWidth: 1,
    borderColor: colors.border,
  },
  cardLabel: { color: colors.muted, fontSize: 13 },
  credit: { marginTop: 8, color: colors.credit, fontSize: 20, fontWeight: '800' },
  debit: { marginTop: 8, color: colors.debit, fontSize: 20, fontWeight: '800' },
  cardMeta: { marginTop: 4, color: colors.muted },
  disclaimer: { marginTop: 12, color: colors.muted, lineHeight: 20 },
  section: { marginTop: 20, marginBottom: 10, fontSize: 18, fontWeight: '700', color: colors.text },
  empty: { color: colors.muted, marginBottom: 12 },
});
