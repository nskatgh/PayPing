import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { ScreenState } from '../components/ScreenState';
import { markAwaitingFirstSync } from '../gmail/firstSync';
import { notifyGmailConnectOpener } from '../gmailConnect';

export function GmailConnectedPage() {
  const navigate = useNavigate();
  const { refreshSession } = useSession();
  const [error, setError] = useState<string | null>(null);
  const [popupDone, setPopupDone] = useState(false);

  useEffect(() => {
    let cancelled = false;
    const finish = async () => {
      try {
        const connection = await api.getGmailConnection();
        await refreshSession();
        if (cancelled) {
          return;
        }
        if (connection.status === 'connected') {
          markAwaitingFirstSync();
        }
        if (connection.status !== 'connected') {
          if (!notifyGmailConnectOpener(false, 'Gmail is not connected yet.')) {
            navigate('/gmail', { replace: true });
          }
          return;
        }
        if (notifyGmailConnectOpener(true)) {
          setPopupDone(true);
          return;
        }
        navigate('/', { replace: true });
      } catch (caught) {
        if (!cancelled) {
          const message = messageFromUnknown(caught, 'Could not confirm the Gmail connection.');
          if (!notifyGmailConnectOpener(false, message)) {
            setError(message);
          }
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

  if (popupDone) {
    return (
      <ScreenState
        title="Gmail connected"
        message="Return to the PayPing tab to continue."
      />
    );
  }

  return <ScreenState loading title="PayPing" message="Finishing Gmail connection." />;
}

export function GmailConnectErrorPage() {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const reason = params.get('reason') || 'Gmail connection was cancelled or denied.';
  const [popupDone, setPopupDone] = useState(false);

  useEffect(() => {
    if (notifyGmailConnectOpener(false, reason)) {
      setPopupDone(true);
    }
  }, [reason]);

  if (popupDone) {
    return (
      <ScreenState
        title="Could not connect Gmail"
        message="Return to the PayPing tab to try again."
      />
    );
  }

  return (
    <ScreenState
      title="Could not connect Gmail"
      message={reason}
      actionLabel="Try again"
      onAction={() => navigate('/gmail')}
    />
  );
}
