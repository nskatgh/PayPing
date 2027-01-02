import { useState } from 'react';
import { signInWithGoogle } from '../auth/google';
import { useSession } from '../auth/SessionProvider';
import { PRIVACY_POLICY_URL, SUPPORT_EMAIL, TERMS_URL, isFirebaseConfigured } from '../config';
import { SUPPORTED_BANK_NAMES } from '../filters';

export function SignInPage() {
  const { signInError } = useSession();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const visibleError = error ?? signInError;

  const onSignIn = async () => {
    setBusy(true);
    setError(null);
    try {
      await signInWithGoogle();
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Google sign-in failed.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <main className="signin">
      <img src="/payping-logo.png" alt="" className="brand-logo" />
      <p className="brand">PayPing</p>
      <h1>Bank activity from email</h1>
      <p>PayPing detects credits, debits, and status changes from bank alerts in Gmail.</p>
      <ul>
        <li>Detects activity from supported bank emails.</li>
        <li>Does not move money or show bank balances.</li>
        <li>App sign-in is separate from Gmail access. You connect Gmail after login.</li>
      </ul>
      <p className="muted">
        Supported banks: {SUPPORTED_BANK_NAMES}. Detected figures are imported from email. They are
        not bank-verified balances.
      </p>
      {!isFirebaseConfigured() ? (
        <p className="error">
          Firebase web sign-in is not configured. Add the VITE_FIREBASE_* values before using this
          app.
        </p>
      ) : null}
      {visibleError ? <p className="error">{visibleError}</p> : null}
      <button type="button" className="button" disabled={busy} onClick={() => onSignIn()}>
        {busy ? 'Signing in…' : 'Sign in with Google'}
      </button>
      <p className="links">
        <a href={PRIVACY_POLICY_URL}>Privacy policy</a>
        <a href={TERMS_URL}>Terms of service</a>
        <a href={`mailto:${SUPPORT_EMAIL}`}>Support</a>
      </p>
    </main>
  );
}
