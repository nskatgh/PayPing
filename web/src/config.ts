export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || 'https://api.payping.cimmple.com';
export const APP_VERSION = import.meta.env.VITE_APP_VERSION || '1.0.0';
export const PRIVACY_POLICY_URL = 'https://payping.cimmple.com/privacy-policy/';
export const TERMS_URL = 'https://payping.cimmple.com/terms-of-service/';
export const SUPPORT_EMAIL = 'contact@cimmple.com';
export const PRODUCT_SITE_URL = 'https://payping.cimmple.com';

export const firebaseConfig = {
  apiKey: import.meta.env.VITE_FIREBASE_API_KEY || '',
  authDomain: import.meta.env.VITE_FIREBASE_AUTH_DOMAIN || 'cimmple-upi-monitor.firebaseapp.com',
  projectId: import.meta.env.VITE_FIREBASE_PROJECT_ID || 'cimmple-upi-monitor',
  appId: import.meta.env.VITE_FIREBASE_APP_ID || '',
  messagingSenderId: import.meta.env.VITE_FIREBASE_MESSAGING_SENDER_ID || '',
};

export const FIREBASE_VAPID_KEY = import.meta.env.VITE_FIREBASE_VAPID_KEY || '';

export function isFirebaseConfigured(): boolean {
  return Boolean(firebaseConfig.apiKey && firebaseConfig.appId);
}
