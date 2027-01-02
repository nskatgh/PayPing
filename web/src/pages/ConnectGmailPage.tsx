import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import { useSession } from '../auth/SessionProvider';
import { StatusBanner } from '../components/StatusBanner';
import { SUPPORTED_BANK_NAMES } from '../filters';
import { isGmailConnectMessage } from '../gmailConnect';
import { markAwaitingFirstSync } from '../gmail/firstSync';

export function ConnectGmailPage() {
  const navigate = useNavigate();
  const { gmail, refreshSession, signOut } = useSession();
  const [busy, setBusy] = useState(false);
  const [polling, setPolling] = useState(false);
  const [consented, setConsented] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const expiresAtRef = useRef<number | null>(null);
  const oauthWindowRef = useRef<Window | null>(null);
  const reconnect = gmail?.status === 'reconnect_required' || Boolean(gmail?.gmailAddress);
  const previouslyDisconnected = gmail?.status === 'disconnected' && Boolean(gmail.gmailAddress);

  const goToApp = useCallback(() => {
    navigate('/', { replace: true });
  }, [navigate]);

  const checkConnection = useCallback(async () => {
    try {
      const connection = await api.getGmailConnection();
      if (connection.status === 'connected') {
        markAwaitingFirstSync();
        await refreshSession();
        setPolling(false);
        oauthWindowRef.current?.close();
        goToApp();
        return true;
      }
    } catch (caught) {
      setError(messageFromUnknown(caught, 'Could not check Gmail connection.'));
    }
    return false;
  }, [goToApp, refreshSession]);

  useEffect(() => {
    const onFocus = () => {
      checkConnection().catch(() => undefined);
    };
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin || !isGmailConnectMessage(event.data)) {
        return;
      }
      if (!event.data.ok) {
        setPolling(false);
        setError(event.data.reason || 'Gmail connection was cancelled or denied.');
        return;
      }
      checkConnection().catch(() => undefined);
    };
    window.addEventListener('focus', onFocus);
    window.addEventListener('message', onMessage);
    return () => {
      window.removeEventListener('focus', onFocus);
      window.removeEventListener('message', onMessage);
    };
  }, [checkConnection]);

  useEffect(() => {
    if (!polling) {
      return undefined;
    }
    const timer = window.setInterval(() => {
      if (expiresAtRef.current && Date.now() > expiresAtRef.current) {
        setPolling(false);
        setError('The Gmail connect session expired. Try connecting again.');
        return;
      }
      checkConnection().catch(() => undefined);
    }, 2500);
    return () => window.clearInterval(timer);
  }, [checkConnection, polling]);

  const onConnect = async () => {
    setBusy(true);
    setError(null);
    try {
      const session = await api.createGmailConnectSession();
      expiresAtRef.current = new Date(session.expiresAt).getTime();
      const authorizationUrl = session.authorizationUrl?.trim();
      if (!authorizationUrl || !authorizationUrl.startsWith('https://')) {
        throw new Error('Gmail authorization is not available.');
      }
      const popup = window.open(authorizationUrl, 'payping-gmail-oauth');
      if (!popup) {
        window.location.assign(authorizationUrl);
        return;
      }
      oauthWindowRef.current = popup;
      setPolling(true);
    } catch (caught) {
      setError(messageFromUnknown(caught, 'Could not start Gmail connection.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="onboard-shell">
      <header className="app-header">
        <div className="brand-lockup">
          <img src="/payping-logo.png" alt="" />
          PayPing
        </div>
        <span className="header-title">Gmail</span>
      </header>
      <main className="page">
        <h1>{reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}</h1>
        <p>
          Choose the Gmail account that receives the bank alerts. It can be the same as your PayPing
          sign-in account, or a different Gmail account. Access is read-only. PayPing does not send
          mail, and Gmail refresh tokens stay on the server.
        </p>
        <ul className="checklist">
          <li>Google will ask you to pick the Gmail account to connect.</li>
          <li>Reads alert emails from {SUPPORTED_BANK_NAMES}.</li>
          <li>Does not send, delete, or change mail.</li>
          <li>Does not store Gmail refresh tokens on this device.</li>
        </ul>
        {gmail?.gmailAddress ? <p className="muted">Last connected account: {gmail.gmailAddress}</p> : null}
        {previouslyDisconnected ? (
          <StatusBanner
            title="Gmail is disconnected"
            message="Already detected transactions stay in PayPing until you delete the account."
          />
        ) : null}
        {gmail?.status === 'reconnect_required' ? (
          <StatusBanner
            tone="warning"
            title="Reconnect needed"
            message="Google access expired or was revoked. Reconnect to resume reading new bank emails."
          />
        ) : null}
        {polling ? (
          <StatusBanner
            title="Waiting for Google"
            message="Finish Gmail access in the other tab, then return to this PayPing tab."
          />
        ) : null}
        {error ? (
          <StatusBanner
            tone="danger"
            title="Could not connect Gmail"
            message={error}
            actionLabel="Try again"
            onAction={() => {
              onConnect().catch(() => undefined);
            }}
          />
        ) : null}
        <label className="consent">
          <input
            type="checkbox"
            checked={consented}
            onChange={event => setConsented(event.target.checked)}
          />
          I understand PayPing will read bank emails in the Gmail account I choose.
        </label>
        <div className="connect-actions">
          <button
            type="button"
            className="button"
            disabled={busy || polling || !consented}
            onClick={() => {
              onConnect().catch(() => undefined);
            }}
          >
            {busy ? 'Opening Google…' : reconnect ? 'Reconnect Gmail' : 'Connect Gmail'}
          </button>
          {gmail?.gmailAddress ? (
            <p>
              <Link to="/">View detected transactions</Link>
            </p>
          ) : null}
          <button type="button" className="text-button" onClick={() => signOut()}>
            Sign out
          </button>
        </div>
      </main>
    </div>
  );
}
