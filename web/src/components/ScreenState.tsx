type Props = {
  title?: string;
  message?: string;
  loading?: boolean;
  brand?: boolean;
  actionLabel?: string;
  onAction?: () => void;
};

export function ScreenState({ title, message, loading, brand, actionLabel, onAction }: Props) {
  return (
    <div className="screen-state">
      {brand ? <img src="/payping-logo.png" alt="PayPing" className="brand-logo screen-logo" /> : null}
      {loading ? <div className="spinner" aria-hidden="true" /> : null}
      {title ? <h1>{title}</h1> : null}
      {message ? <p>{message}</p> : null}
      {actionLabel && onAction ? (
        <button type="button" className="button" onClick={onAction}>
          {actionLabel}
        </button>
      ) : null}
    </div>
  );
}
