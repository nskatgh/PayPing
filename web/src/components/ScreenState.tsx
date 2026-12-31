type Props = {
  title?: string;
  message?: string;
  loading?: boolean;
  actionLabel?: string;
  onAction?: () => void;
};

export function ScreenState({ title, message, loading, actionLabel, onAction }: Props) {
  return (
    <div className="screen-state">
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
