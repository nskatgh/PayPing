import React, { useEffect } from 'react';
import { StyleSheet, Text } from 'react-native';
import { NavigationContainer } from '@react-navigation/native';
import { createNativeStackNavigator } from '@react-navigation/native-stack';
import { createBottomTabNavigator } from '@react-navigation/bottom-tabs';
import { useSession } from '../auth/SessionProvider';
import { BrandMark } from '../components/BrandMark';
import { DashboardStatusButton } from '../components/DashboardStatusButton';
import { TransactionsFiltersButton } from '../components/TransactionsFiltersButton';
import { ScreenState } from '../components/ScreenState';
import {
  DashboardTabIcon,
  SettingsTabIcon,
  TransactionsTabIcon,
} from '../components/TabIcon';
import { ConnectGmailScreen } from '../screens/ConnectGmailScreen';
import { DashboardScreen } from '../screens/DashboardScreen';
import { SettingsScreen } from '../screens/SettingsScreen';
import { SignInScreen } from '../screens/SignInScreen';
import { TransactionDetailScreen } from '../screens/TransactionDetailScreen';
import { TransactionListScreen } from '../screens/TransactionListScreen';
import { colors } from '../theme';
import { pressDashboardStatus } from './dashboardStatus';
import { navigationRef, openPendingTransaction } from './navigationRef';
import { pressTransactionsFilters } from './transactionsFilters';
import type { MainTabParamList, RootStackParamList } from './types';

const Stack = createNativeStackNavigator<RootStackParamList>();
const Tabs = createBottomTabNavigator<MainTabParamList>();

function DashboardBrandHeader() {
  return <BrandMark />;
}

function DashboardHeaderRight() {
  return <DashboardStatusButton onPress={pressDashboardStatus} />;
}

function TransactionsHeaderRight() {
  return <TransactionsFiltersButton onPress={pressTransactionsFilters} />;
}

function TabBarLabel({
  focused,
  color,
  children,
}: {
  focused: boolean;
  color: string;
  children: string;
}) {
  return (
    <Text style={[styles.tabLabel, focused ? styles.tabLabelFocused : styles.tabLabelIdle, { color }]}>
      {children}
    </Text>
  );
}

function MainTabs() {
  return (
    <Tabs.Navigator
      initialRouteName="Dashboard"
      screenOptions={{
        headerStyle: { backgroundColor: colors.surface },
        headerTitleStyle: { color: colors.text },
        sceneStyle: { backgroundColor: colors.background },
        tabBarActiveTintColor: colors.primaryDark,
        tabBarInactiveTintColor: colors.muted,
        tabBarActiveBackgroundColor: colors.chip,
        tabBarLabelPosition: 'below-icon',
        tabBarLabel: TabBarLabel,
        tabBarItemStyle: {
          marginHorizontal: 8,
          marginVertical: 6,
          borderRadius: 16,
        },
        tabBarStyle: { height: 76, paddingTop: 4, paddingBottom: 8 },
        tabBarIconStyle: { marginBottom: 2 },
      }}>
      <Tabs.Screen
        name="Dashboard"
        component={DashboardScreen}
        options={{
          title: 'PayPing',
          headerTitle: DashboardBrandHeader,
          headerTitleAlign: 'left',
          headerRight: DashboardHeaderRight,
          tabBarLabel: 'Dashboard',
          tabBarIcon: DashboardTabIcon,
        }}
      />
      <Tabs.Screen
        name="Transactions"
        component={TransactionListScreen}
        options={{
          title: 'Transactions',
          headerRight: TransactionsHeaderRight,
          tabBarLabel: 'Transactions',
          tabBarIcon: TransactionsTabIcon,
        }}
      />
      <Tabs.Screen
        name="Settings"
        component={SettingsScreen}
        options={{
          title: 'Settings',
          tabBarLabel: 'Settings',
          tabBarIcon: SettingsTabIcon,
        }}
      />
    </Tabs.Navigator>
  );
}

export function RootNavigator() {
  const {
    initializing,
    firebaseUser,
    gmail,
    sessionError,
    accountUnavailable,
    refreshSession,
    signOut,
  } = useSession();
  const signedIn = Boolean(firebaseUser);
  const neverConnected = gmail?.status === 'disconnected' && !gmail.gmailAddress;

  useEffect(() => {
    if (signedIn && gmail && !accountUnavailable) {
      openPendingTransaction();
    }
  }, [accountUnavailable, gmail, signedIn]);

  if (initializing || (signedIn && !gmail && !sessionError && !accountUnavailable)) {
    return (
      <ScreenState
        loading
        brand
        message="Bank credit and debit activity detected from email."
      />
    );
  }

  if (signedIn && accountUnavailable) {
    return (
      <ScreenState
        brand
        title="This account is being deleted"
        message="PayPing is removing this account and its stored data. Sign out to continue."
        actionLabel="Sign out"
        onAction={() => {
          signOut().catch(() => undefined);
        }}
      />
    );
  }

  if (signedIn && sessionError && !gmail) {
    return (
      <ScreenState
        brand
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
        if (signedIn && gmail && !accountUnavailable) {
          openPendingTransaction();
        }
      }}>
      <Stack.Navigator
        initialRouteName={signedIn && neverConnected ? 'ConnectGmail' : signedIn ? 'Main' : 'SignIn'}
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
        ) : (
          <>
            <Stack.Screen name="Main" component={MainTabs} options={{ headerShown: false }} />
            <Stack.Screen
              name="ConnectGmail"
              component={ConnectGmailScreen}
              options={{ title: 'Gmail' }}
            />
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

const styles = StyleSheet.create({
  tabLabel: { fontSize: 13, marginBottom: 2 },
  tabLabelFocused: { fontWeight: '800' },
  tabLabelIdle: { fontWeight: '600' },
});
