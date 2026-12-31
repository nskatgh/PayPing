import {
  GoogleAuthProvider,
  getRedirectResult,
  signInWithPopup,
  signInWithRedirect,
  signOut,
} from 'firebase/auth';
import { getAuth } from '../api/firebaseAuth';
import { isFirebaseConfigured } from '../config';

function isMobileBrowser(): boolean {
  return /Android|iPhone|iPad|iPod/i.test(navigator.userAgent);
}

export async function completeRedirectSignIn(): Promise<void> {
  if (!isFirebaseConfigured()) {
    return;
  }
  await getRedirectResult(getAuth());
}

export async function signInWithGoogle(): Promise<void> {
  if (!isFirebaseConfigured()) {
    throw new Error('Firebase web sign-in is not configured yet.');
  }

  const provider = new GoogleAuthProvider();
  provider.setCustomParameters({ prompt: 'select_account' });
  const auth = getAuth();

  if (isMobileBrowser()) {
    await signInWithRedirect(auth, provider);
    return;
  }

  try {
    await signInWithPopup(auth, provider);
  } catch (error) {
    const code = typeof error === 'object' && error && 'code' in error ? String(error.code) : '';
    if (code === 'auth/popup-blocked' || code === 'auth/cancelled-popup-request') {
      await signInWithRedirect(auth, provider);
      return;
    }
    if (code === 'auth/popup-closed-by-user') {
      throw new Error('Google sign-in was cancelled.');
    }
    throw error instanceof Error ? error : new Error('Google sign-in failed.');
  }
}

export async function signOutFromFirebase(): Promise<void> {
  if (!isFirebaseConfigured()) {
    return;
  }
  await signOut(getAuth());
}
