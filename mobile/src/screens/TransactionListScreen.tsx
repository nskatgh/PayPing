import React, { useEffect, useMemo, useState } from 'react';
import {
  ActivityIndicator,
  FlatList,
  Modal,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { useInfiniteQuery } from '@tanstack/react-query';
import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { PrimaryButton, TextButton } from '../components/Button';
import { Chip } from '../components/Chip';
import { ConnectionBanner } from '../components/ConnectionBanner';
import { ScreenState } from '../components/ScreenState';
import { SegmentedControl } from '../components/SegmentedControl';
import { TransactionRow } from '../components/TransactionRow';
import { LIST_PERIODS, SUPPORTED_BANKS } from '../filters';
import { daysAgoIso } from '../format';
import { setTransactionsFiltersPressHandler } from '../navigation/transactionsFilters';
import type { MainTabParamList, RootStackParamList } from '../navigation/types';
import { colors, radii, spacing } from '../theme';

const DIRECTIONS = [
  { label: 'All', value: undefined },
  { label: 'Credit', value: 'credit' },
  { label: 'Debit', value: 'debit' },
];

const STATUSES = [
  { label: 'Any', value: undefined },
  { label: 'Success', value: 'success' },
  { label: 'Failed', value: 'failed' },
  { label: 'Pending', value: 'pending' },
];

const BANK_OPTIONS = [
  { label: 'All', value: undefined },
  ...SUPPORTED_BANKS.map(bank => ({ label: bank.label, value: bank.value })),
];

const SEARCH_DEBOUNCE_MS = 400;

type HeaderProps = {
  query: string;
  onQueryChange: (value: string) => void;
  periodLabel: string;
  bankLabel: string;
  directionLabel: string;
  statusLabel: string;
  countLabel: string;
  filtersActive: boolean;
  onOpenFilters: () => void;
  onClearFilters: () => void;
};

function TransactionListHeader({
  query,
  onQueryChange,
  periodLabel,
  bankLabel,
  directionLabel,
  statusLabel,
  countLabel,
  filtersActive,
  onOpenFilters,
  onClearFilters,
}: HeaderProps) {
  return (
    <View>
      <ConnectionBanner />
      <TextInput
        accessibilityLabel="Search transactions"
        placeholder="Search name, UTR, or bank"
        placeholderTextColor={colors.muted}
        value={query}
        onChangeText={onQueryChange}
        style={styles.input}
        autoCorrect={false}
        autoCapitalize="none"
        returnKeyType="search"
      />
      <View style={styles.chipRow}>
        <Chip label={periodLabel} selected onPress={onOpenFilters} />
        <Chip label={bankLabel} selected onPress={onOpenFilters} />
        <Chip label={directionLabel} selected onPress={onOpenFilters} />
        <Chip label={statusLabel} selected onPress={onOpenFilters} />
      </View>
      <View style={styles.metaRow}>
        <Text style={styles.count}>{countLabel}</Text>
        {filtersActive ? (
          <Pressable accessibilityRole="button" onPress={onClearFilters}>
            <Text style={styles.clear}>Clear filters</Text>
          </Pressable>
        ) : null}
      </View>
    </View>
  );
}

export function TransactionListScreen() {
  const navigation = useNavigation<NativeStackNavigationProp<RootStackParamList>>();
  const route = useRoute<RouteProp<MainTabParamList, 'Transactions'>>();
  const [direction, setDirection] = useState<string | undefined>(route.params?.direction);
  const [status, setStatus] = useState<string | undefined>();
  const [bank, setBank] = useState<string | undefined>();
  const [days, setDays] = useState<number | null>(route.params?.days ?? null);
  const [query, setQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [refreshing, setRefreshing] = useState(false);

  useEffect(() => {
    const handle = setTimeout(() => {
      setDebouncedQuery(query.trim());
    }, SEARCH_DEBOUNCE_MS);
    return () => clearTimeout(handle);
  }, [query]);

  useEffect(() => {
    if (route.params?.direction !== undefined) {
      setDirection(route.params.direction);
    }
    if (route.params?.days !== undefined) {
      setDays(route.params.days ?? null);
    }
  }, [route.params?.days, route.params?.direction]);

  useEffect(() => {
    setTransactionsFiltersPressHandler(() => setFiltersOpen(true));
    return () => setTransactionsFiltersPressHandler(null);
  }, []);

  const filters = useMemo(() => {
    const range = days ? daysAgoIso(days) : undefined;
    return {
      direction,
      status,
      bank,
      q: debouncedQuery || undefined,
      from: range?.from,
      to: range?.to,
      limit: 20,
    };
  }, [bank, days, debouncedQuery, direction, status]);

  const filtersActive = Boolean(direction || status || bank || days || query.trim());
  const extraFiltersActive = Boolean(direction || status || bank || days);

  const listQuery = useInfiniteQuery({
    queryKey: ['transactions', filters],
    queryFn: ({ pageParam }) => api.listTransactions({ ...filters, cursor: pageParam }),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: lastPage => lastPage.nextCursor ?? undefined,
    placeholderData: previousData => previousData,
  });

  const items = listQuery.data?.pages.flatMap(page => page.items) ?? [];

  const periodLabel = LIST_PERIODS.find(option => option.days === days)?.label ?? 'All';
  const bankLabel = SUPPORTED_BANKS.find(option => option.value === bank)?.label ?? 'All banks';
  const directionLabel =
    direction === 'credit' ? 'Credit' : direction === 'debit' ? 'Debit' : 'All types';
  const statusLabel = status ? status.charAt(0).toUpperCase() + status.slice(1) : 'Any status';

  const clearFilters = () => {
    setDirection(undefined);
    setStatus(undefined);
    setBank(undefined);
    setDays(null);
    setQuery('');
    setDebouncedQuery('');
  };

  const filtersModal = (
    <Modal
      visible={filtersOpen}
      animationType="slide"
      transparent
      onRequestClose={() => setFiltersOpen(false)}>
      <View style={styles.modalRoot}>
        <Pressable style={styles.backdrop} onPress={() => setFiltersOpen(false)} />
        <View style={styles.sheet}>
          <Text style={styles.sheetTitle}>Filters</Text>
          <ScrollView>
            <Text style={styles.groupLabel}>Period</Text>
            <SegmentedControl
              options={LIST_PERIODS.map(option => ({ label: option.label, value: option.days }))}
              value={days}
              onChange={setDays}
            />
            <Text style={styles.groupLabel}>Bank</Text>
            <View style={styles.chipWrap}>
              {BANK_OPTIONS.map(option => (
                <Chip
                  key={option.label}
                  label={option.label}
                  selected={bank === option.value}
                  onPress={() => setBank(option.value)}
                />
              ))}
            </View>
            <Text style={styles.groupLabel}>Type</Text>
            <SegmentedControl options={DIRECTIONS} value={direction} onChange={setDirection} />
            <Text style={styles.groupLabel}>Status</Text>
            <SegmentedControl options={STATUSES} value={status} onChange={setStatus} />
          </ScrollView>
          <View style={styles.sheetActions}>
            {extraFiltersActive ? (
              <TextButton
                label="Reset filters"
                onPress={() => {
                  setDirection(undefined);
                  setStatus(undefined);
                  setBank(undefined);
                  setDays(null);
                }}
              />
            ) : null}
            <PrimaryButton label="Show results" onPress={() => setFiltersOpen(false)} />
          </View>
        </View>
      </View>
    </Modal>
  );

  if (listQuery.isLoading && !listQuery.data) {
    return (
      <View style={styles.container}>
        <ScreenState loading title="Loading transactions" />
        {filtersModal}
      </View>
    );
  }

  if (listQuery.isError && !listQuery.data) {
    return (
      <View style={styles.container}>
        <ScreenState
          title="Could not load transactions"
          message={messageFromUnknown(listQuery.error, 'Try again in a moment.')}
          actionLabel="Try again"
          onAction={() => listQuery.refetch()}
        />
        {filtersModal}
      </View>
    );
  }

  return (
    <View style={styles.container}>
      <FlatList
        data={items}
        keyExtractor={item => item.id}
        style={styles.listView}
        contentContainerStyle={styles.list}
        keyboardShouldPersistTaps="handled"
        refreshing={refreshing}
        onRefresh={() => {
          setRefreshing(true);
          listQuery.refetch().finally(() => setRefreshing(false));
        }}
        onEndReached={() => {
          if (listQuery.hasNextPage && !listQuery.isFetchingNextPage) {
            listQuery.fetchNextPage();
          }
        }}
        ListHeaderComponent={
          <TransactionListHeader
            query={query}
            onQueryChange={setQuery}
            periodLabel={periodLabel}
            bankLabel={bankLabel}
            directionLabel={directionLabel}
            statusLabel={statusLabel}
            countLabel={`${items.length}${listQuery.hasNextPage ? '+' : ''} detected`}
            filtersActive={filtersActive}
            onOpenFilters={() => setFiltersOpen(true)}
            onClearFilters={clearFilters}
          />
        }
        ListEmptyComponent={
          <Text style={styles.empty}>
            {filtersActive
              ? 'No transactions match these filters.'
              : 'No bank activity has been detected from email yet.'}
          </Text>
        }
        ListFooterComponent={
          listQuery.isFetchingNextPage ? (
            <ActivityIndicator color={colors.primary} style={styles.footer} />
          ) : undefined
        }
        renderItem={({ item }) => (
          <TransactionRow
            item={item}
            onPress={() => navigation.navigate('TransactionDetail', { transactionId: item.id })}
          />
        )}
      />
      {filtersModal}
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  listView: { flex: 1 },
  input: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.md,
    paddingHorizontal: spacing.md,
    paddingVertical: 10,
    color: colors.text,
    marginBottom: spacing.md,
  },
  chipRow: {
    flexDirection: 'row',
    flexWrap: 'nowrap',
    gap: spacing.sm,
    marginBottom: spacing.md,
  },
  metaRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    marginBottom: spacing.sm,
  },
  count: { color: colors.muted, fontWeight: '600' },
  clear: { color: colors.primary, fontWeight: '700' },
  list: { padding: spacing.lg, paddingBottom: spacing.xl },
  empty: { color: colors.muted, textAlign: 'center', marginTop: spacing.xl },
  footer: { marginVertical: spacing.lg },
  modalRoot: { flex: 1, justifyContent: 'flex-end' },
  backdrop: { ...StyleSheet.absoluteFill, backgroundColor: 'rgba(18, 33, 28, 0.35)' },
  sheet: {
    backgroundColor: colors.surface,
    borderTopLeftRadius: radii.lg,
    borderTopRightRadius: radii.lg,
    maxHeight: '85%',
    padding: spacing.lg,
    paddingBottom: spacing.xl,
  },
  chipWrap: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing.sm,
  },
  sheetTitle: { fontSize: 20, fontWeight: '800', color: colors.text, marginBottom: spacing.md },
  groupLabel: {
    marginTop: spacing.md,
    marginBottom: spacing.sm,
    color: colors.muted,
    fontWeight: '700',
    fontSize: 13,
  },
  sheetActions: { marginTop: spacing.lg, gap: spacing.sm },
});
