import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useInfiniteQuery } from '@tanstack/react-query';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { ConnectionBanner } from '../components/ConnectionBanner';
import { StatusBanner } from '../components/StatusBanner';
import { firstSyncWaitExpired, isAwaitingFirstSync } from '../gmail/firstSync';
import { ScreenState } from '../components/ScreenState';
import { TransactionRow } from '../components/TransactionRow';
import { LIST_PERIODS, SUPPORTED_BANKS } from '../filters';
import { daysAgoIso } from '../format';

const SEARCH_DEBOUNCE_MS = 400;

export function TransactionListPage() {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [direction, setDirection] = useState<string | undefined>(params.get('direction') || undefined);
  const [status, setStatus] = useState<string | undefined>();
  const [bank, setBank] = useState<string | undefined>();
  const [days, setDays] = useState<number | null>(params.get('days') ? Number(params.get('days')) : null);
  const [query, setQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');
  const [filtersOpen, setFiltersOpen] = useState(false);

  useEffect(() => {
    const handle = window.setTimeout(() => setDebouncedQuery(query.trim()), SEARCH_DEBOUNCE_MS);
    return () => window.clearTimeout(handle);
  }, [query]);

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

  const listQuery = useInfiniteQuery({
    queryKey: ['transactions', filters],
    queryFn: ({ pageParam }) => api.listTransactions({ ...filters, cursor: pageParam }),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: lastPage => lastPage.nextCursor ?? undefined,
    refetchInterval: isAwaitingFirstSync() && !firstSyncWaitExpired() ? 3000 : false,
  });

  const items = listQuery.data?.pages.flatMap(page => page.items) ?? [];

  if (listQuery.isLoading && !listQuery.data) {
    return <ScreenState loading title="Loading transactions" />;
  }

  if (listQuery.isError && !listQuery.data) {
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
    <main className="page">
      <div className="toolbar">
        <h1>Transactions</h1>
        <button type="button" className="text-button" onClick={() => setFiltersOpen(true)}>
          Filters
        </button>
      </div>
      <ConnectionBanner />
      {isAwaitingFirstSync() && !firstSyncWaitExpired() && items.length === 0 && !filtersActive ? (
        <StatusBanner
          title="Reading bank emails"
          message="PayPing is checking the connected Gmail account. Detections usually appear here in a few seconds."
        />
      ) : null}
      <input
        aria-label="Search transactions"
        placeholder="Search name, UTR, or bank"
        value={query}
        onChange={event => setQuery(event.target.value)}
      />
      <p className="muted">
        {items.length}
        {listQuery.hasNextPage ? '+' : ''} detected
        {filtersActive ? (
          <>
            {' '}
            <button
              type="button"
              className="text-button"
              onClick={() => {
                setDirection(undefined);
                setStatus(undefined);
                setBank(undefined);
                setDays(null);
                setQuery('');
                setDebouncedQuery('');
              }}
            >
              Clear filters
            </button>
          </>
        ) : null}
      </p>
      {items.length === 0 ? (
        <p className="muted">
          {filtersActive
            ? 'No transactions match these filters.'
            : isAwaitingFirstSync() && !firstSyncWaitExpired()
              ? 'Looking for bank alerts in Gmail…'
              : 'No bank activity has been detected from email yet.'}
        </p>
      ) : null}
      {items.map(item => (
        <TransactionRow
          key={item.id}
          item={item}
          onClick={() => navigate(`/transactions/${item.id}`)}
        />
      ))}
      {listQuery.hasNextPage ? (
        <button
          type="button"
          className="button secondary"
          disabled={listQuery.isFetchingNextPage}
          onClick={() => listQuery.fetchNextPage()}
        >
          {listQuery.isFetchingNextPage ? 'Loading…' : 'Load more'}
        </button>
      ) : null}
      {filtersOpen ? (
        <div className="modal">
          <button type="button" className="backdrop" aria-label="Close filters" onClick={() => setFiltersOpen(false)} />
          <div className="sheet">
            <h2>Filters</h2>
            <p className="muted">Period</p>
            <div className="chip-row wrap">
              {LIST_PERIODS.map(option => (
                <button
                  key={option.label}
                  type="button"
                  className={days === option.days ? 'chip selected' : 'chip'}
                  onClick={() => setDays(option.days)}
                >
                  {option.label}
                </button>
              ))}
            </div>
            <p className="muted">Bank</p>
            <div className="chip-row wrap">
              <button
                type="button"
                className={!bank ? 'chip selected' : 'chip'}
                onClick={() => setBank(undefined)}
              >
                All
              </button>
              {SUPPORTED_BANKS.map(option => (
                <button
                  key={option.value}
                  type="button"
                  className={bank === option.value ? 'chip selected' : 'chip'}
                  onClick={() => setBank(option.value)}
                >
                  {option.label}
                </button>
              ))}
            </div>
            <p className="muted">Type</p>
            <div className="chip-row">
              {[
                { label: 'All', value: undefined },
                { label: 'Credit', value: 'credit' },
                { label: 'Debit', value: 'debit' },
              ].map(option => (
                <button
                  key={option.label}
                  type="button"
                  className={direction === option.value ? 'chip selected' : 'chip'}
                  onClick={() => setDirection(option.value)}
                >
                  {option.label}
                </button>
              ))}
            </div>
            <p className="muted">Status</p>
            <div className="chip-row wrap">
              {[
                { label: 'Any', value: undefined },
                { label: 'Success', value: 'success' },
                { label: 'Failed', value: 'failed' },
                { label: 'Pending', value: 'pending' },
              ].map(option => (
                <button
                  key={option.label}
                  type="button"
                  className={status === option.value ? 'chip selected' : 'chip'}
                  onClick={() => setStatus(option.value)}
                >
                  {option.label}
                </button>
              ))}
            </div>
            <button type="button" className="button" onClick={() => setFiltersOpen(false)}>
              Show results
            </button>
          </div>
        </div>
      ) : null}
    </main>
  );
}
