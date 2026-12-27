import React, {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from 'react';
import { getAuth, onAuthStateChanged, type User } from '@react-native-firebase/auth';
import { useQueryClient } from '@tanstack/react-query';
import { api } from '../api/client';
import { isAccountUnavailable, messageFromUnknown } from '../api/errors';
import type { CurrentUser, GmailConnection } from '../api/types';
import {
  deactivateRegisteredDevice,
  registerPushDevice,
  subscribeToTokenRefresh,
} from '../notifications/push';
import { configureGoogleSignIn, signOutFromGoogleAndFirebase } from './google';

type SessionContextValue = {
  initializing: boolean;
  firebaseUser: User | null;
  profile: CurrentUser | null;
  gmail: GmailConnection | null;
  sessionError: string | null;
  accountUnavailable: boolean;
  refreshSession: () => Promise<void>;
  signOut: () => Promise<void>;
};

const SessionContext = createContext<SessionContextValue | undefined>(undefined);

export function SessionProvider({ children }: { children: React.ReactNode }) {
  const queryClient = useQueryClient();
  const [initializing, setInitializing] = useState(true);
  const [firebaseUser, setFirebaseUser] = useState<User | null>(null);
  const [profile, setProfile] = useState<CurrentUser | null>(null);
  const [gmail, setGmail] = useState<GmailConnection | null>(null);
  const [sessionError, setSessionError] = useState<string | null>(null);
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
      const [nextProfile, nextGmail] = await Promise.all([
        api.getMe(),
        api.getGmailConnection(),
      ]);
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
    configureGoogleSignIn();
    const unsubscribe = onAuthStateChanged(getAuth(), user => {
      setFirebaseUser(user);
      loadSession(user).finally(() => setInitializing(false));
    });
    return unsubscribe;
  }, [loadSession]);

  useEffect(() => {
    if (!firebaseUser) {
      return undefined;
    }
    return subscribeToTokenRefresh();
  }, [firebaseUser]);

  const refreshSession = useCallback(async () => {
    await loadSession(getAuth().currentUser);
  }, [loadSession]);

  const signOut = useCallback(async () => {
    await deactivateRegisteredDevice();
    await signOutFromGoogleAndFirebase();
    queryClient.clear();
  }, [queryClient]);

  const value = useMemo(
    () => ({
      initializing,
      firebaseUser,
      profile,
      gmail,
      sessionError,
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
