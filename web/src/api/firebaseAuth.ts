import { initializeApp, getApps, type FirebaseApp } from 'firebase/app';
import { getAuth as getFirebaseAuth, type Auth } from 'firebase/auth';
import { firebaseConfig, isFirebaseConfigured } from '../config';

let app: FirebaseApp | null = null;
let auth: Auth | null = null;

export function getFirebaseApp(): FirebaseApp {
  if (!isFirebaseConfigured()) {
    throw new Error('Firebase web app is not configured. Add the VITE_FIREBASE_* values.');
  }
  if (!app) {
    app = getApps()[0] ?? initializeApp(firebaseConfig);
  }
  return app;
}

export function getAuth(): Auth {
  if (!auth) {
    auth = getFirebaseAuth(getFirebaseApp());
  }
  return auth;
}

export { getIdToken } from 'firebase/auth';
