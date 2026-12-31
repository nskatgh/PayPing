import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { ScreenState } from '../components/ScreenState';
import { StatusBanner } from '../components/StatusBanner';
import { TransactionRow } from '../components/TransactionRow';
import { PERIODS } from '../filters';
import { daysAgoIso, formatDateTime, formatInr } from '../format';

export function DashboardPage() {
  const navigate = useNavigate();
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
    <main className="page">
      <div className="toolbar">
        <h1>Dashboard</h1>
        <button
          type="button"
          className="text-button"
          onClick={() => {
            if (gmail?.status === 'connected') {
              setProvenanceOpen(true);
              return;
            }
            navigate('/gmail');
          }}
        >
          {gmail?.status === 'connected' ? 'Detected from email' : 'Connect Gmail'}
        </button>
      </div>
      <div className="chip-row">
        {PERIODS.map(period => (
          <button
            key={period.days}
            type="button"
            className={days === period.days ? 'chip selected' : 'chip'}
            onClick={() => setDays(period.days)}
          >
            {period.label}
          </button>
        ))}
      </div>
      <div className="stat-grid">
        <button
          type="button"
          className="stat-card"
          onClick={() => navigate(`/transactions?direction=credit&days=${days}`)}
        >
          <span>Detected credits</span>
          <strong className="credit">{formatInr(summary?.detectedCreditTotal ?? 0)}</strong>
          <span>{summary?.detectedCreditCount ?? 0} items</span>
        </button>
        <button
          type="button"
          className="stat-card"
          onClick={() => navigate(`/transactions?direction=debit&days=${days}`)}
        >
          <span>Detected debits</span>
          <strong className="debit">{formatInr(summary?.detectedDebitTotal ?? 0)}</strong>
          <span>{summary?.detectedDebitCount ?? 0} items</span>
        </button>
      </div>
      <StatusBanner
        title="These are not account balances"
        message={
          summary?.description ||
          'Totals of detected transactions imported from bank email. These are not account balances.'
        }
      />
      <h2>Recent detections</h2>
      {recentQuery.isError ? (
        <p className="muted">{messageFromUnknown(recentQuery.error, 'Could not load recent transactions.')}</p>
      ) : null}
      {recentQuery.data?.items.length === 0 ? (
        <p className="muted">
          No detections in this period.{' '}
          <button type="button" className="text-button" onClick={() => navigate('/transactions')}>
            View all transactions
          </button>
        </p>
      ) : null}
      {recentQuery.data?.items.map(item => (
        <TransactionRow
          key={item.id}
          item={item}
          onClick={() => navigate(`/transactions/${item.id}`)}
        />
      ))}
      {provenanceOpen ? (
        <div className="modal">
          <button type="button" className="backdrop" aria-label="Close" onClick={() => setProvenanceOpen(false)} />
          <div className="sheet">
            <h2>Detected from bank email</h2>
            <p>These figures come from bank alerts found in the connected Gmail account. They are not account balances.</p>
            {gmail?.gmailAddress ? <p>Watching {gmail.gmailAddress}</p> : null}
            {lastUpdated ? <p>Last updated {formatDateTime(new Date(lastUpdated).toISOString())}</p> : null}
            <button type="button" className="button" onClick={() => setProvenanceOpen(false)}>
              Close
            </button>
          </div>
        </div>
      ) : null}
    </main>
  );
}
