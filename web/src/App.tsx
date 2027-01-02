import { useEffect, useState } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { useSession } from './auth/SessionProvider';
import { AppLayout } from './components/AppLayout';
import { ScreenState } from './components/ScreenState';
import { getNotificationPermissionState } from './notifications/push';
import { ConnectGmailPage } from './pages/ConnectGmailPage';
import { DashboardPage } from './pages/DashboardPage';
import { GmailConnectedPage, GmailConnectErrorPage } from './pages/GmailCallbackPages';
import { isNotificationOnboardingDone } from './notifications/onboarding';
import { NotificationOnboardingPage } from './pages/NotificationOnboardingPage';
import { SettingsPage } from './pages/SettingsPage';
import { SignInPage } from './pages/SignInPage';
import { TransactionDetailPage } from './pages/TransactionDetailPage';
import { TransactionListPage } from './pages/TransactionListPage';

export default function App() {
  const {
    initializing,
    firebaseUser,
    gmail,
    sessionError,
    accountUnavailable,
    refreshSession,
    signOut,
  } = useSession();
  const signedIn = Boolean(firebaseUser);
  const neverConnected = gmail?.status === 'disconnected' && !gmail.gmailAddress;
  const location = useLocation();
  const gmailCallback =
    location.pathname === '/gmail/connected' || location.pathname === '/gmail/connect-error';
  const [notifyGate, setNotifyGate] = useState<'checking' | 'prompt' | 'done'>('checking');

  useEffect(() => {
    if (!signedIn) {
      setNotifyGate('checking');
      return undefined;
    }

    let cancelled = false;
    getNotificationPermissionState()
      .then(state => {
        if (cancelled) {
          return;
        }
        if (isNotificationOnboardingDone() || state !== 'unknown') {
          setNotifyGate('done');
          return;
        }
        setNotifyGate('prompt');
      })
      .catch(() => {
        if (!cancelled) {
          setNotifyGate('done');
        }
      });

    return () => {
      cancelled = true;
    };
  }, [signedIn]);

  if (initializing || (signedIn && !gmail && !sessionError && !accountUnavailable)) {
    return (
      <ScreenState
        brand
        loading
        message="Bank credit and debit activity detected from email."
      />
    );
  }

  if (signedIn && accountUnavailable) {
    return (
      <ScreenState
        brand
        title="This account is being deleted"
        message="PayPing is removing this account and its stored data. Sign out to continue."
        actionLabel="Sign out"
        onAction={() => {
          signOut().catch(() => undefined);
        }}
      />
    );
  }

  if (signedIn && sessionError && !gmail) {
    return (
      <ScreenState
        brand
        title="Could not load PayPing"
        message={sessionError}
        actionLabel="Try again"
        onAction={() => {
          refreshSession().catch(() => undefined);
        }}
      />
    );
  }

  if (!signedIn) {
    return (
      <Routes>
        <Route path="/sign-in" element={<SignInPage />} />
        <Route path="*" element={<Navigate to="/sign-in" replace />} />
      </Routes>
    );
  }

  if (!gmailCallback && notifyGate === 'checking') {
    return (
      <ScreenState
        brand
        loading
        message="Bank credit and debit activity detected from email."
      />
    );
  }

  if (!gmailCallback && notifyGate === 'prompt') {
    return <NotificationOnboardingPage onDone={() => setNotifyGate('done')} />;
  }

  return (
    <Routes>
      <Route path="/gmail" element={<ConnectGmailPage />} />
      <Route path="/gmail/connected" element={<GmailConnectedPage />} />
      <Route path="/gmail/connect-error" element={<GmailConnectErrorPage />} />
      <Route element={<AppLayout />}>
        <Route path="/" element={neverConnected ? <Navigate to="/gmail" replace /> : <DashboardPage />} />
        <Route path="/transactions" element={<TransactionListPage />} />
        <Route path="/transactions/:transactionId" element={<TransactionDetailPage />} />
        <Route path="/settings" element={<SettingsPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
