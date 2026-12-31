import { useNavigate } from 'react-router-dom';
import { useSession } from '../auth/SessionProvider';
import { StatusBanner } from './StatusBanner';

export function ConnectionBanner() {
  const navigate = useNavigate();
  const { gmail } = useSession();

  if (!gmail || gmail.status === 'connected') {
    return null;
  }

  if (gmail.status === 'reconnect_required') {
    return (
      <StatusBanner
        tone="warning"
        title="Gmail reconnect needed"
        message="PayPing cannot read new bank emails until you reconnect Gmail. Already detected transactions stay in the app."
        actionLabel="Reconnect Gmail"
        onAction={() => navigate('/gmail')}
      />
    );
  }

  return (
    <StatusBanner
      tone="warning"
      title="Gmail is disconnected"
      message="New bank emails are not being read. Already detected transactions stay available until you delete the account."
      actionLabel="Reconnect Gmail"
      onAction={() => navigate('/gmail')}
    />
  );
}
