import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api/client';
import { messageFromUnknown } from '../api/errors';
import type { NotificationPreferences } from '../api/types';
import { useSession } from '../auth/SessionProvider';
import { StatusBanner } from '../components/StatusBanner';
import { APP_VERSION, PRIVACY_POLICY_URL, SUPPORT_EMAIL, TERMS_URL } from '../config';
import { formatGmailStatus } from '../format';
import {
  getNotificationPermissionState,
  isIosBrowser,
  isStandaloneDisplay,
  registerPushDevice,
  type NotificationPermissionState,
} from '../notifications/push';

const defaultPreferences: NotificationPreferences = {
  notifyCredits: true,
  notifyDebits: true,
  notifyStatusUpdates: true,
};

export function SettingsPage() {
  const { gmail, profile, refreshSession, signOut } = useSession();
  const [message, setMessage] = useState<string | null>(null);
  const [saved, setSaved] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [preferences, setPreferences] = useState<NotificationPreferences>(defaultPreferences);
  const [permission, setPermission] = useState<NotificationPermissionState>('unknown');

  const loadPreferences = useCallback(async () => {
    try {
      setPreferences(await api.getNotificationPreferences());
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not load notification preferences.'));
    }
  }, []);

  const loadPermission = useCallback(async () => {
    setPermission(await getNotificationPermissionState());
  }, []);

  useEffect(() => {
    loadPreferences().catch(() => undefined);
    loadPermission().catch(() => undefined);
  }, [loadPermission, loadPreferences]);

  const disconnect = async () => {
    if (
      !window.confirm(
        'Disconnect Gmail? PayPing will stop reading new bank emails. Already detected transactions stay until you delete the account.',
      )
    ) {
      return;
    }
    setBusy(true);
    setMessage(null);
    try {
      await api.disconnectGmail();
      await refreshSession();
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not disconnect Gmail.'));
    } finally {
      setBusy(false);
    }
  };

  const updatePreference = async (patch: Partial<NotificationPreferences>) => {
    const next = { ...preferences, ...patch };
    setPreferences(next);
    setMessage(null);
    setSaved(null);
    try {
      setPreferences(await api.updateNotificationPreferences(next));
      setSaved('Saved');
    } catch (error) {
      setPreferences(preferences);
      setMessage(messageFromUnknown(error, 'Could not update notification preferences.'));
    }
  };

  const deleteAccount = async () => {
    if (
      !window.confirm(
        'Delete account and data? This permanently removes your PayPing account, Gmail connection, detected transactions, devices, and queued notifications.',
      )
    ) {
      return;
    }
    if (!window.confirm('Delete permanently? This cannot be undone.')) {
      return;
    }
    setBusy(true);
    setMessage(null);
    try {
      await api.deleteAccount();
      await signOut();
    } catch (error) {
      setMessage(messageFromUnknown(error, 'Could not delete the account.'));
      setBusy(false);
    }
  };

  const enableAlerts = async () => {
    const registered = await registerPushDevice({ requestPermission: true });
    await loadPermission();
    if (!registered) {
      setMessage('Browser alerts were not enabled. Transaction history still works.');
    }
  };

  const permissionLabel =
    permission === 'allowed'
      ? 'Notifications are allowed in this browser.'
      : permission === 'denied'
        ? 'Notifications are off. Transaction history still works. Allow alerts in the browser site settings if you want them later.'
        : permission === 'unsupported'
          ? 'This browser does not support web push. Transaction history still works.'
          : 'Notification permission has not been confirmed yet.';

  return (
    <main className="page">
      <h1>Settings</h1>
      <section className="card">
        <h2>Account</h2>
        <p>{profile?.email || 'Signed in'}</p>
      </section>
      <section className="card">
        <h2>Gmail</h2>
        <p>{gmail?.gmailAddress || 'No Gmail account connected'}</p>
        <p className="badge">{formatGmailStatus(gmail?.status)}</p>
        <p className="muted">
          Disconnect stops new Gmail reads. Detected transactions remain until you delete the account.
        </p>
        {gmail?.status === 'connected' ? (
          <button type="button" className="button" disabled={busy} onClick={() => disconnect()}>
            {busy ? 'Working…' : 'Disconnect Gmail'}
          </button>
        ) : (
          <>
            <StatusBanner
              title={gmail?.status === 'reconnect_required' ? 'Reconnect needed' : 'History is still available'}
              message="Already detected transactions stay in PayPing. Reconnect to resume reading new bank emails."
            />
            <Link className="button" to="/gmail">
              Reconnect Gmail
            </Link>
          </>
        )}
      </section>
      <section className="card">
        <h2>Notifications</h2>
        <p className="muted">{permissionLabel}</p>
        {isIosBrowser() && !isStandaloneDisplay() ? (
          <p className="muted">
            On iPhone and iPad, add PayPing to the Home Screen before enabling alerts. Safari tabs
            cannot receive web push.
          </p>
        ) : null}
        {permission !== 'allowed' && permission !== 'unsupported' ? (
          <button type="button" className="button" onClick={() => enableAlerts()}>
            Enable browser alerts
          </button>
        ) : null}
        <p className="muted">Lock-screen text stays minimal. PayPing fetches details after you open an alert.</p>
        <PreferenceRow
          label="Credit detections"
          checked={preferences.notifyCredits}
          onChange={value => updatePreference({ notifyCredits: value })}
        />
        <PreferenceRow
          label="Debit detections"
          checked={preferences.notifyDebits}
          onChange={value => updatePreference({ notifyDebits: value })}
        />
        <PreferenceRow
          label="Failed, pending, refund, and reversal alerts"
          checked={preferences.notifyStatusUpdates}
          onChange={value => updatePreference({ notifyStatusUpdates: value })}
        />
        {saved ? <p className="saved">{saved}</p> : null}
      </section>
      <section className="card">
        <h2>Privacy</h2>
        <p>
          <a href={PRIVACY_POLICY_URL}>Privacy policy</a>
        </p>
        <p>
          <a href={TERMS_URL}>Terms of service</a>
        </p>
        <p>
          <a href={`mailto:${SUPPORT_EMAIL}`}>{SUPPORT_EMAIL}</a>
        </p>
        <p className="muted">App version {APP_VERSION}</p>
      </section>
      {message ? <p className="error">{message}</p> : null}
      <section className="card">
        <h2>Danger zone</h2>
        <p className="muted">
          Deletion disconnects Gmail, cancels queued notifications, and removes stored PayPing data.
        </p>
        <button type="button" className="button danger" disabled={busy} onClick={() => deleteAccount()}>
          {busy ? 'Working…' : 'Delete account and data'}
        </button>
      </section>
      <button type="button" className="button secondary" disabled={busy} onClick={() => signOut()}>
        Sign out
      </button>
    </main>
  );
}

function PreferenceRow({
  label,
  checked,
  onChange,
}: {
  label: string;
  checked: boolean;
  onChange: (value: boolean) => void;
}) {
  return (
    <label className="preference">
      <span>{label}</span>
      <input type="checkbox" checked={checked} onChange={event => onChange(event.target.checked)} />
    </label>
  );
}
