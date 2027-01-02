import { useState } from 'react';
import { markNotificationOnboardingDone } from '../notifications/onboarding';
import { isIosBrowser, isStandaloneDisplay, registerPushDevice } from '../notifications/push';

type Props = {
  onDone: () => void;
};

export function NotificationOnboardingPage({ onDone }: Props) {
  const [busy, setBusy] = useState(false);
  const iosNeedsHomeScreen = isIosBrowser() && !isStandaloneDisplay();

  const finish = () => {
    markNotificationOnboardingDone();
    onDone();
  };

  const allow = async () => {
    setBusy(true);
    try {
      await registerPushDevice({ requestPermission: true });
    } finally {
      setBusy(false);
      finish();
    }
  };

  return (
    <main className="page onboard">
      <img src="/payping-logo.png" alt="" className="brand-logo" />
      <p className="brand">PayPing</p>
      <h1>Stay updated on detections</h1>
      <p>
        PayPing asks for notification permission after sign-in. Lock-screen text stays minimal.
        Transaction history still works if you skip alerts.
      </p>
      {iosNeedsHomeScreen ? (
        <p className="muted">
          On iPhone and iPad, add PayPing to the Home Screen before enabling alerts. Safari tabs
          cannot receive web push.
        </p>
      ) : null}
      {iosNeedsHomeScreen ? (
        <button type="button" className="button" onClick={finish}>
          Continue
        </button>
      ) : (
        <>
          <button type="button" className="button" disabled={busy} onClick={() => allow()}>
            {busy ? 'Asking…' : 'Allow notifications'}
          </button>
          <button type="button" className="text-button onboard-skip" onClick={finish}>
            Not now
          </button>
        </>
      )}
    </main>
  );
}
