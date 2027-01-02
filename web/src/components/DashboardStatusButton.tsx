import { useSession } from '../auth/SessionProvider';

type Props = {
  onPress: () => void;
};

function statusLabel(status: string | undefined): string {
  if (status === 'connected') {
    return 'Connected';
  }
  if (status === 'reconnect_required') {
    return 'Reconnect';
  }
  return 'Disconnected';
}

export function DashboardStatusButton({ onPress }: Props) {
  const { gmail } = useSession();
  const status = gmail?.status;
  const connected = status === 'connected';
  const reconnect = status === 'reconnect_required';
  const tone = connected ? 'connected' : reconnect ? 'reconnect' : 'disconnected';

  return (
    <button
      type="button"
      className={`status-chip ${tone}`}
      aria-label={
        connected ? 'Gmail connected. Show detection details' : `${statusLabel(status)}. Open Gmail connection`
      }
      onClick={onPress}
    >
      <span className="status-dot" aria-hidden="true" />
      {statusLabel(status)}
    </button>
  );
}
