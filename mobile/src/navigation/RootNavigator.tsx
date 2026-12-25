import React, { useEffect } from 'react';
import { NavigationContainer } from '@react-navigation/native';
import { createNativeStackNavigator } from '@react-navigation/native-stack';
import { createBottomTabNavigator } from '@react-navigation/bottom-tabs';
import { useSession } from '../auth/SessionProvider';
import { ScreenState } from '../components/ScreenState';
import { ConnectGmailScreen } from '../screens/ConnectGmailScreen';
import { DashboardScreen } from '../screens/DashboardScreen';
import { SettingsScreen } from '../screens/SettingsScreen';
import { SignInScreen } from '../screens/SignInScreen';
import { TransactionDetailScreen } from '../screens/TransactionDetailScreen';
import { TransactionListScreen } from '../screens/TransactionListScreen';
import { colors } from '../theme';
import { navigationRef, openPendingTransaction } from './navigationRef';
import type { MainTabParamList, RootStackParamList } from './types';

const Stack = createNativeStackNavigator<RootStackParamList>();
const Tabs = createBottomTabNavigator<MainTabParamList>();

function MainTabs() {
  return (
    <Tabs.Navigator
      screenOptions={{
        headerStyle: { backgroundColor: colors.surface },
        headerTitleStyle: { color: colors.text },
        tabBarActiveTintColor: colors.primary,
        tabBarInactiveTintColor: colors.muted,
      }}>
      <Tabs.Screen name="Dashboard" component={DashboardScreen} />
      <Tabs.Screen name="Transactions" component={TransactionListScreen} />
      <Tabs.Screen name="Settings" component={SettingsScreen} />
    </Tabs.Navigator>
  );
}

export function RootNavigator() {
  const { initializing, firebaseUser, gmail, sessionError, refreshSession } = useSession();
  const signedIn = Boolean(firebaseUser);
  const gmailReady = gmail?.status === 'connected';

  useEffect(() => {
    if (signedIn && gmailReady) {
      openPendingTransaction();
    }
  }, [gmailReady, signedIn]);

  if (initializing || (signedIn && !gmail && !sessionError)) {
    return <ScreenState loading title="Starting PayPing" />;
  }

  if (signedIn && sessionError && !gmail) {
    return (
      <ScreenState
        title="Could not load PayPing"
        message={sessionError}
        actionLabel="Try again"
        onAction={() => {
          refreshSession().catch(() => undefined);
        }}
      />
    );
  }

  return (
    <NavigationContainer
      ref={navigationRef}
      onReady={() => {
        if (signedIn && gmailReady) {
          openPendingTransaction();
        }
      }}>
      <Stack.Navigator
        screenOptions={{
          headerStyle: { backgroundColor: colors.surface },
          headerTitleStyle: { color: colors.text },
          contentStyle: { backgroundColor: colors.background },
        }}>
        {!signedIn ? (
          <Stack.Screen
            name="SignIn"
            component={SignInScreen}
            options={{ headerShown: false }}
          />
        ) : !gmailReady ? (
          <Stack.Screen
            name="ConnectGmail"
            component={ConnectGmailScreen}
            options={{ title: 'Gmail' }}
          />
        ) : (
          <>
            <Stack.Screen name="Main" component={MainTabs} options={{ headerShown: false }} />
            <Stack.Screen
              name="TransactionDetail"
              component={TransactionDetailScreen}
              options={{ title: 'Transaction' }}
            />
          </>
        )}
      </Stack.Navigator>
    </NavigationContainer>
  );
}
