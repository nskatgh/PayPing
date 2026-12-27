import {
  GoogleSignin,
  isErrorWithCode,
  isSuccessResponse,
  statusCodes,
} from '@react-native-google-signin/google-signin';
import {
  GoogleAuthProvider,
  getAuth,
  signInWithCredential,
  signOut,
} from '@react-native-firebase/auth';
import { GOOGLE_WEB_CLIENT_ID } from '../config';

let configured = false;

export function configureGoogleSignIn(): void {
  if (configured) {
    return;
  }
  GoogleSignin.configure({
    webClientId: GOOGLE_WEB_CLIENT_ID,
  });
  configured = true;
}

export function messageFromGoogleSignIn(error: unknown): string {
  if (isErrorWithCode(error)) {
    if (error.code === statusCodes.SIGN_IN_CANCELLED) {
      return 'Google sign-in was cancelled.';
    }
    if (error.code === statusCodes.IN_PROGRESS) {
      return 'Google sign-in is already in progress.';
    }
    if (error.code === statusCodes.PLAY_SERVICES_NOT_AVAILABLE) {
      return 'Google Play Services is missing or needs an update.';
    }
  }
  if (error instanceof Error && error.message) {
    return error.message;
  }
  return 'Google sign-in failed.';
}

export async function signInWithGoogle(): Promise<void> {
  configureGoogleSignIn();
  try {
    await GoogleSignin.hasPlayServices({ showPlayServicesUpdateDialog: true });
    const response = await GoogleSignin.signIn();
    if (!isSuccessResponse(response)) {
      throw new Error('Google sign-in was cancelled.');
    }

    const idToken = response.data.idToken;
    if (!idToken) {
      throw new Error('Google sign-in did not return an ID token.');
    }

    const credential = GoogleAuthProvider.credential(idToken);
    await signInWithCredential(getAuth(), credential);
  } catch (error) {
    throw new Error(messageFromGoogleSignIn(error));
  }
}

export async function signOutFromGoogleAndFirebase(): Promise<void> {
  configureGoogleSignIn();
  try {
    await GoogleSignin.signOut();
  } catch {
    // Firebase sign-out still proceeds if the Google session is already gone.
  }
  await signOut(getAuth());
}
