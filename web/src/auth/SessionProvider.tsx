import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { onAuthStateChanged, type User } from 'firebase/auth';
import { useQueryClient } from '@tanstack/react-query';
import { api } from '../api/client';
import { getAuth } from '../api/firebaseAuth';
import { isAccountUnavailable, messageFromUnknown } from '../api/errors';
import type { CurrentUser, GmailConnection } from '../api/types';
import { isFirebaseConfigured } from '../config';
import {
  deactivateRegisteredDevice,
  registerPushDevice,
  subscribeToForegroundMessages,
} from '../notifications/push';
import { completeRedirectSignIn, signOutFromFirebase } from './google';

type SessionContextValue = {
  initializing: boolean;
  firebaseUser: User | null;
  profile: CurrentUser | null;
  gmail: GmailConnection | null;
  sessionError: string | null;
  signInError: string | null;
  accountUnavailable: boolean;
  refreshSession: () => Promise<void>;
  signOut: () => Promise<void>;
};

const SessionContext = createContext<SessionContextValue | undefined>(undefined);

export function SessionProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [initializing, setInitializing] = useState(true);
  const [firebaseUser, setFirebaseUser] = useState<User | null>(null);
  const [profile, setProfile] = useState<CurrentUser | null>(null);
  const [gmail, setGmail] = useState<GmailConnection | null>(null);
  const [sessionError, setSessionError] = useState<string | null>(null);
  const [signInError, setSignInError] = useState<string | null>(null);
  const [accountUnavailable, setAccountUnavailable] = useState(false);

  const loadSession = useCallback(async (user: User | null) => {
    if (!user) {
      setProfile(null);
      setGmail(null);
      setSessionError(null);
      setAccountUnavailable(false);
      return;
    }

    try {
      const [nextProfile, nextGmail] = await Promise.all([api.getMe(), api.getGmailConnection()]);
      setProfile(nextProfile);
      setGmail(nextGmail);
      setSessionError(null);
      setAccountUnavailable(false);
      await registerPushDevice();
    } catch (error) {
      if (isAccountUnavailable(error)) {
        setProfile(null);
        setGmail(null);
        setSessionError(null);
        setAccountUnavailable(true);
        return;
      }
      setAccountUnavailable(false);
      setSessionError(messageFromUnknown(error, 'Could not load your PayPing account.'));
    }
  }, []);

  useEffect(() => {
    if (!isFirebaseConfigured()) {
      setInitializing(false);
      return undefined;
    }

    let unsubscribe: (() => void) | undefined;
    completeRedirectSignIn()
      .catch(error => {
        setSignInError(error instanceof Error ? error.message : 'Google sign-in failed.');
      })
      .finally(() => {
        unsubscribe = onAuthStateChanged(getAuth(), user => {
          setFirebaseUser(user);
          if (user) {
            setSignInError(null);
          }
          loadSession(user).finally(() => setInitializing(false));
        });
      });
    return () => unsubscribe?.();
  }, [loadSession]);

  useEffect(() => {
    if (!firebaseUser) {
      return undefined;
    }
    return subscribeToForegroundMessages();
  }, [firebaseUser]);

  const refreshSession = useCallback(async () => {
    if (!isFirebaseConfigured()) {
      return;
    }
    await loadSession(getAuth().currentUser);
  }, [loadSession]);

  const signOut = useCallback(async () => {
    await deactivateRegisteredDevice();
    await signOutFromFirebase();
    queryClient.clear();
  }, [queryClient]);

  const value = useMemo(
    () => ({
      initializing,
      firebaseUser,
      profile,
      gmail,
      sessionError,
      signInError,
      accountUnavailable,
      refreshSession,
      signOut,
    }),
    [
      accountUnavailable,
      firebaseUser,
      gmail,
      initializing,
      profile,
      refreshSession,
      sessionError,
      signInError,
      signOut,
    ],
  );

  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession(): SessionContextValue {
  const value = useContext(SessionContext);
  if (!value) {
    throw new Error('useSession must be used within SessionProvider');
  }
  return value;
}
