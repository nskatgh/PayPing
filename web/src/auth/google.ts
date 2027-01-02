import {
  GoogleAuthProvider,
  getRedirectResult,
  signInWithPopup,
  signOut,
} from 'firebase/auth';
import { getAuth } from '../api/firebaseAuth';
import { isFirebaseConfigured } from '../config';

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

  try {
    await signInWithPopup(auth, provider);
  } catch (error) {
    const code = typeof error === 'object' && error && 'code' in error ? String(error.code) : '';
    if (code === 'auth/popup-blocked') {
      throw new Error('Google sign-in popup was blocked. Allow popups for this site and try again.');
    }
    if (code === 'auth/popup-closed-by-user' || code === 'auth/cancelled-popup-request') {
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
