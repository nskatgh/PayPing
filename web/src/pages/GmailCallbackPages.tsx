import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { ScreenState } from '../components/ScreenState';

export function GmailConnectedPage() {
  const navigate = useNavigate();
  const { refreshSession } = useSession();
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    const finish = async () => {
      try {
        const connection = await api.getGmailConnection();
        await refreshSession();
        if (!cancelled) {
          navigate(connection.status === 'connected' ? '/' : '/gmail', { replace: true });
        }
      } catch (caught) {
        if (!cancelled) {
          setError(messageFromUnknown(caught, 'Could not confirm the Gmail connection.'));
        }
      }
    };
    finish().catch(() => undefined);
    return () => {
      cancelled = true;
    };
  }, [navigate, refreshSession]);

  if (error) {
    return (
      <ScreenState
        title="Could not confirm Gmail"
        message={error}
        actionLabel="Back to Gmail"
        onAction={() => navigate('/gmail')}
      />
    );
  }

  return <ScreenState loading title="Gmail connected" message="Returning to PayPing." />;
}

export function GmailConnectErrorPage() {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const reason = params.get('reason') || 'Gmail connection was cancelled or denied.';

  return (
    <ScreenState
      title="Could not connect Gmail"
      message={reason}
      actionLabel="Try again"
      onAction={() => navigate('/gmail')}
    />
  );
}
