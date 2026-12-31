import type { TransactionListItem } from '../api/types';
import { formatDateTime, formatDirection, formatInr, formatStatus } from '../format';

type Props = {
  item: TransactionListItem;
  onClick: () => void;
};

export function TransactionRow({ item, onClick }: Props) {
  const amountClass = item.direction === 'debit' ? 'debit' : 'credit';
  return (
    <button type="button" className="transaction-row" onClick={onClick}>
      <span className="transaction-main">
        <strong>{item.counterpartyName || item.bankName || 'Bank activity'}</strong>
        <span>
          {formatDirection(item.direction)} · {formatStatus(item.status)}
          {item.bankName ? ` · ${item.bankName}` : ''}
        </span>
        <span>{formatDateTime(item.transactionAt || item.firstDetectedAt)}</span>
        <span className="provenance">{item.provenance}</span>
      </span>
      <span className={`amount ${amountClass}`}>{formatInr(item.amount, item.currency)}</span>
    </button>
  );
}
