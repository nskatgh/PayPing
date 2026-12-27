import React, { useMemo, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useQuery } from '@tanstack/react-query';
import type { CompositeNavigationProp } from '@react-navigation/native';
import { useNavigation } from '@react-navigation/native';
import type { BottomTabNavigationProp } from '@react-navigation/bottom-tabs';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { Chip } from '../components/Chip';
import { ScreenState } from '../components/ScreenState';
import { StatusBanner } from '../components/StatusBanner';
import { TransactionRow } from '../components/TransactionRow';
import { PERIODS } from '../filters';
import { daysAgoIso, formatDateTime, formatInr } from '../format';
import type { MainTabParamList, RootStackParamList } from '../navigation/types';
import { colors, radii, spacing } from '../theme';

type DashboardNavigation = CompositeNavigationProp<
  BottomTabNavigationProp<MainTabParamList, 'Dashboard'>,
  NativeStackNavigationProp<RootStackParamList>
>;

export function DashboardScreen() {
  const navigation = useNavigation<DashboardNavigation>();
  const [days, setDays] = useState(30);
  const range = useMemo(() => daysAgoIso(days), [days]);

  const summaryQuery = useQuery({
    queryKey: ['dashboard', range.from, range.to],
    queryFn: () => api.getDashboardSummary(range.from, range.to),
  });
  const recentQuery = useQuery({
    queryKey: ['transactions', 'recent', range.from, range.to],
    queryFn: () => api.listTransactions({ from: range.from, to: range.to, limit: 5 }),
  });

  const openTransactions = (direction?: string) => {
    navigation.navigate('Transactions', { direction, days });
  };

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
  const lastUpdated = Math.max(summaryQuery.dataUpdatedAt, recentQuery.dataUpdatedAt);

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
      {lastUpdated ? (
        <Text style={styles.updated}>Last updated {formatDateTime(new Date(lastUpdated).toISOString())}</Text>
      ) : null}
      <View style={styles.periodRow}>
        {PERIODS.map(period => (
          <Chip
            key={period.days}
            label={period.label}
            selected={days === period.days}
            onPress={() => setDays(period.days)}
          />
        ))}
      </View>
      <View style={styles.cardRow}>
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="View detected credits"
          onPress={() => openTransactions('credit')}
          style={styles.card}>
          <Text style={styles.cardLabel}>Detected credits</Text>
          <Text style={styles.credit}>{formatInr(summary?.detectedCreditTotal ?? 0)}</Text>
          <Text style={styles.cardMeta}>{summary?.detectedCreditCount ?? 0} items</Text>
        </Pressable>
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="View detected debits"
          onPress={() => openTransactions('debit')}
          style={styles.card}>
          <Text style={styles.cardLabel}>Detected debits</Text>
          <Text style={styles.debit}>{formatInr(summary?.detectedDebitTotal ?? 0)}</Text>
          <Text style={styles.cardMeta}>{summary?.detectedDebitCount ?? 0} items</Text>
        </Pressable>
      </View>
      <StatusBanner
        title="These are not account balances"
        message={
          summary?.description ||
          'Totals of detected transactions imported from bank email. These are not account balances.'
        }
      />
      <Text style={styles.section}>Recent detections</Text>
      {recentQuery.isError ? (
        <Text style={styles.empty}>
          {messageFromUnknown(recentQuery.error, 'Could not load recent transactions.')}
        </Text>
      ) : null}
      {recentQuery.data?.items.length === 0 ? (
        <View>
          <Text style={styles.empty}>No detections in this period.</Text>
          <Pressable
            accessibilityRole="button"
            onPress={() => navigation.navigate('Transactions', { days: null })}>
            <Text style={styles.link}>View all transactions</Text>
          </Pressable>
        </View>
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
  content: { padding: spacing.lg, paddingBottom: spacing.xxl },
  kicker: { color: colors.primaryDark, fontWeight: '700', marginBottom: spacing.xs },
  updated: { color: colors.muted, marginBottom: spacing.md },
  periodRow: { flexDirection: 'row', gap: spacing.sm, marginBottom: spacing.lg },
  cardRow: { flexDirection: 'row', gap: spacing.md, marginBottom: spacing.md },
  card: {
    flex: 1,
    backgroundColor: colors.surface,
    borderRadius: radii.lg,
    padding: spacing.lg,
    borderWidth: 1,
    borderColor: colors.border,
  },
  cardLabel: { color: colors.muted, fontSize: 13 },
  credit: { marginTop: spacing.sm, color: colors.credit, fontSize: 20, fontWeight: '800' },
  debit: { marginTop: spacing.sm, color: colors.debit, fontSize: 20, fontWeight: '800' },
  cardMeta: { marginTop: spacing.xs, color: colors.muted },
  section: { marginTop: spacing.sm, marginBottom: spacing.md, fontSize: 18, fontWeight: '700', color: colors.text },
  empty: { color: colors.muted, marginBottom: spacing.sm },
  link: { color: colors.primary, fontWeight: '700', marginBottom: spacing.md },
});
