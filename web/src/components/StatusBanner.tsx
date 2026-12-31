type Props = {
  title: string;
  message?: string;
  actionLabel?: string;
  onAction?: () => void;
  tone?: 'info' | 'warning' | 'danger';
};

export function StatusBanner({ title, message, actionLabel, onAction, tone = 'info' }: Props) {
  return (
    <div className={`banner ${tone}`} role="status">
      <strong>{title}</strong>
      {message ? <p>{message}</p> : null}
      {actionLabel && onAction ? (
        <button type="button" className="text-button" onClick={onAction}>
          {actionLabel}
        </button>
      ) : null}
    </div>
  );
}
