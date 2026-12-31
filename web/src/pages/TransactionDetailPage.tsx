import { useState } from 'react';
import { useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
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

export function TransactionDetailPage() {
  const { transactionId = '' } = useParams();
  const [copied, setCopied] = useState(false);
  const detailQuery = useQuery({
    queryKey: ['transaction', transactionId],
    queryFn: () => api.getTransaction(transactionId),
    enabled: Boolean(transactionId),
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

  const extraFields = [
    { label: 'Counterparty', value: detail.counterpartyName },
    { label: 'UPI ID', value: detail.counterpartyUpiId },
    { label: 'Account', value: detail.maskedAccountIdentifier },
    { label: 'Bank', value: detail.bankName },
    { label: 'First detected', value: formatDateTime(detail.firstDetectedAt) },
    { label: 'Confidence', value: formatConfidence(detail.confidence) },
  ].filter(field => Boolean(field.value) && field.value !== 'Date unavailable');

  const copyUtr = async () => {
    if (!detail.utrReference) {
      return;
    }
    await navigator.clipboard.writeText(detail.utrReference);
    setCopied(true);
  };

  const reportHref = `mailto:${SUPPORT_EMAIL}?subject=${encodeURIComponent('PayPing incorrect detection')}&body=${encodeURIComponent(
    `Please review this detected transaction.\n\nTransaction ID: ${detail.id}\nAmount: ${formatInr(detail.amount, detail.currency)}\nDirection: ${formatDirection(detail.direction)}\nStatus: ${formatStatus(detail.status)}\n`,
  )}`;

  return (
    <main className="page">
      <StatusBanner title={detail.provenance || 'Detected from bank email'} />
      <p className={`hero-amount ${detail.direction === 'debit' ? 'debit' : 'credit'}`}>
        {formatInr(detail.amount, detail.currency)}
      </p>
      <p className="muted">
        {formatDirection(detail.direction)} · {formatStatus(detail.status)}
      </p>
      <Info label="Date" value={formatDateTime(detail.transactionAt || detail.firstDetectedAt)} />
      {detail.utrReference ? (
        <div className="info">
          <span>UTR / reference</span>
          <strong>{detail.utrReference}</strong>
          <button type="button" className="text-button" onClick={() => copyUtr()}>
            {copied ? 'Copied' : 'Copy UTR'}
          </button>
        </div>
      ) : null}
      {extraFields.length > 0 ? <h2>More details</h2> : null}
      {extraFields.map(field => (
        <Info key={field.label} label={field.label} value={field.value} />
      ))}
      <h2>Event timeline</h2>
      {detail.events.length === 0 ? (
        <p className="muted">No related events are stored for this detection.</p>
      ) : (
        detail.events.map((event, index) => (
          <div key={event.id} className="event">
            <span className="event-index">{index + 1}</span>
            <div>
              <strong>
                {formatEventType(event.eventType)} · {formatStatus(event.eventStatus)}
              </strong>
              <p>{formatDateTime(event.eventAt || event.createdAt)}</p>
              {event.amount !== null ? <p>{formatInr(event.amount, detail.currency)}</p> : null}
            </div>
          </div>
        ))
      )}
      <p>
        <a href={reportHref}>Report incorrect detection</a>
      </p>
    </main>
  );
}

function Info({ label, value }: { label: string; value: string | null | undefined }) {
  if (!value) {
    return null;
  }
  return (
    <div className="info">
      <span>{label}</span>
      <strong>{value}</strong>
    </div>
  );
}
