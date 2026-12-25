import React, { useMemo, useState } from 'react';
import {
  ActivityIndicator,
  FlatList,
  Pressable,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { useInfiniteQuery } from '@tanstack/react-query';
import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { ScreenState } from '../components/ScreenState';
import { TransactionRow } from '../components/TransactionRow';
import type { RootStackParamList } from '../navigation/types';
import { colors } from '../theme';

const DIRECTIONS = [
  { label: 'All', value: undefined },
  { label: 'Credit', value: 'credit' },
  { label: 'Debit', value: 'debit' },
];

const STATUSES = [
  { label: 'Any status', value: undefined },
  { label: 'Success', value: 'success' },
  { label: 'Failed', value: 'failed' },
  { label: 'Pending', value: 'pending' },
];

export function TransactionListScreen() {
  const navigation = useNavigation<NativeStackNavigationProp<RootStackParamList>>();
  const [direction, setDirection] = useState<string | undefined>();
  const [status, setStatus] = useState<string | undefined>();
  const [bank, setBank] = useState('');
  const [query, setQuery] = useState('');

  const filters = useMemo(
    () => ({
      direction,
      status,
      bank: bank.trim() || undefined,
      q: query.trim() || undefined,
      limit: 20,
    }),
    [bank, direction, query, status],
  );

  const listQuery = useInfiniteQuery({
    queryKey: ['transactions', filters],
    queryFn: ({ pageParam }) => api.listTransactions({ ...filters, cursor: pageParam }),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: lastPage => lastPage.nextCursor ?? undefined,
  });

  const items = listQuery.data?.pages.flatMap(page => page.items) ?? [];

  if (listQuery.isLoading) {
    return <ScreenState loading title="Loading transactions" />;
  }

  if (listQuery.isError) {
    return (
      <ScreenState
        title="Could not load transactions"
        message={messageFromUnknown(listQuery.error, 'Try again in a moment.')}
        actionLabel="Try again"
        onAction={() => listQuery.refetch()}
      />
    );
  }

  return (
    <View style={styles.container}>
      <TextInput
        accessibilityLabel="Search transactions"
        placeholder="Search name, UTR, or bank"
        placeholderTextColor={colors.muted}
        value={query}
        onChangeText={setQuery}
        style={styles.input}
      />
      <TextInput
        accessibilityLabel="Filter by bank"
        placeholder="Bank name"
        placeholderTextColor={colors.muted}
        value={bank}
        onChangeText={setBank}
        style={styles.input}
      />
      <View style={styles.row}>
        {DIRECTIONS.map(option => (
          <Pressable
            key={option.label}
            onPress={() => setDirection(option.value)}
            style={[styles.chip, direction === option.value ? styles.chipActive : null]}>
            <Text style={styles.chipText}>{option.label}</Text>
          </Pressable>
        ))}
      </View>
      <View style={styles.row}>
        {STATUSES.map(option => (
          <Pressable
            key={option.label}
            onPress={() => setStatus(option.value)}
            style={[styles.chip, status === option.value ? styles.chipActive : null]}>
            <Text style={styles.chipText}>{option.label}</Text>
          </Pressable>
        ))}
      </View>
      <FlatList
        data={items}
        keyExtractor={item => item.id}
        contentContainerStyle={styles.list}
        refreshing={listQuery.isRefetching}
        onRefresh={() => listQuery.refetch()}
        onEndReached={() => {
          if (listQuery.hasNextPage && !listQuery.isFetchingNextPage) {
            listQuery.fetchNextPage();
          }
        }}
        ListEmptyComponent={
          <Text style={styles.empty}>No matching transactions were detected from bank email.</Text>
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
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background, padding: 16 },
  input: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 12,
    paddingHorizontal: 12,
    paddingVertical: 10,
    color: colors.text,
    marginBottom: 10,
  },
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: 8, marginBottom: 10 },
  chip: {
    borderRadius: 999,
    borderWidth: 1,
    borderColor: colors.border,
    backgroundColor: colors.surface,
    paddingHorizontal: 10,
    paddingVertical: 6,
  },
  chipActive: { backgroundColor: colors.chip, borderColor: colors.primary },
  chipText: { color: colors.text, fontWeight: '600', fontSize: 13 },
  list: { paddingBottom: 24 },
  empty: { color: colors.muted, textAlign: 'center', marginTop: 24 },
  footer: { marginVertical: 16 },
});
