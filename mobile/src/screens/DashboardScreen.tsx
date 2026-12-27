import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Modal,
  Pressable,
  RefreshControl,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { useQuery } from '@tanstack/react-query';
import type { CompositeNavigationProp } from '@react-navigation/native';
import { useNavigation } from '@react-navigation/native';
import type { BottomTabNavigationProp } from '@react-navigation/bottom-tabs';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { Chip } from '../components/Chip';
import { ScreenState } from '../components/ScreenState';
import { StatusBanner } from '../components/StatusBanner';
import { TransactionRow } from '../components/TransactionRow';
import { PERIODS } from '../filters';
import { daysAgoIso, formatDateTime, formatInr } from '../format';
import { setDashboardStatusPressHandler } from '../navigation/dashboardStatus';
import type { MainTabParamList, RootStackParamList } from '../navigation/types';
import { colors, radii, spacing } from '../theme';

type DashboardNavigation = CompositeNavigationProp<
  BottomTabNavigationProp<MainTabParamList, 'Dashboard'>,
  NativeStackNavigationProp<RootStackParamList>
>;

export function DashboardScreen() {
  const navigation = useNavigation<DashboardNavigation>();
  const { gmail } = useSession();
  const [days, setDays] = useState(7);
  const [provenanceOpen, setProvenanceOpen] = useState(false);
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

  const onStatusPress = useCallback(() => {
    if (gmail?.status === 'connected') {
      setProvenanceOpen(true);
      return;
    }
    navigation.navigate('ConnectGmail');
  }, [gmail?.status, navigation]);

  useEffect(() => {
    setDashboardStatusPressHandler(onStatusPress);
    return () => setDashboardStatusPressHandler(null);
  }, [onStatusPress]);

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
      <Modal
        visible={provenanceOpen}
        animationType="fade"
        transparent
        onRequestClose={() => setProvenanceOpen(false)}>
        <View style={styles.modalRoot}>
          <Pressable style={styles.backdrop} onPress={() => setProvenanceOpen(false)} />
          <View style={styles.sheet}>
            <Text style={styles.sheetTitle}>Detected from bank email</Text>
            <Text style={styles.sheetBody}>
              These figures come from bank alerts found in the connected Gmail account. They are
              not account balances.
            </Text>
            {gmail?.gmailAddress ? (
              <Text style={styles.sheetMeta}>Watching {gmail.gmailAddress}</Text>
            ) : null}
            {lastUpdated ? (
              <Text style={styles.sheetMeta}>
                Last updated {formatDateTime(new Date(lastUpdated).toISOString())}
              </Text>
            ) : null}
            <Pressable
              accessibilityRole="button"
              accessibilityLabel="Close detection details"
              onPress={() => setProvenanceOpen(false)}
              style={styles.sheetClose}>
              <Text style={styles.sheetCloseText}>Close</Text>
            </Pressable>
          </View>
        </View>
      </Modal>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  scroll: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.lg, paddingBottom: spacing.xxl },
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
  modalRoot: { flex: 1, justifyContent: 'center', padding: spacing.lg },
  backdrop: { ...StyleSheet.absoluteFill, backgroundColor: 'rgba(18, 33, 28, 0.35)' },
  sheet: {
    backgroundColor: colors.surface,
    borderRadius: radii.lg,
    padding: spacing.lg,
  },
  sheetTitle: { fontSize: 18, fontWeight: '800', color: colors.text, marginBottom: spacing.sm },
  sheetBody: { color: colors.muted, lineHeight: 20 },
  sheetMeta: { marginTop: spacing.sm, color: colors.text, fontWeight: '600' },
  sheetClose: { marginTop: spacing.lg, alignSelf: 'flex-end' },
  sheetCloseText: { color: colors.primary, fontWeight: '700' },
});
