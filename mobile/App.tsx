import React, { useEffect } from 'react';
import { StatusBar } from 'react-native';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import {
  getInitialNotification,
  getMessaging,
  onNotificationOpenedApp,
} from '@react-native-firebase/messaging';
import { SessionProvider } from './src/auth/SessionProvider';
import { RootNavigator } from './src/navigation/RootNavigator';
import { queueTransactionNavigation } from './src/navigation/navigationRef';
import { transactionIdFromNotificationData } from './src/notifications/transactionId';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      staleTime: 15_000,
    },
  },
});

function NotificationRouter() {
  useEffect(() => {
    const messaging = getMessaging();

    getInitialNotification(messaging)
      .then(message => {
        const transactionId = transactionIdFromNotificationData(message?.data);
        if (transactionId) {
          queueTransactionNavigation(transactionId);
        }
      })
      .catch(() => undefined);

    return onNotificationOpenedApp(messaging, message => {
      const transactionId = transactionIdFromNotificationData(message.data);
      if (transactionId) {
        queueTransactionNavigation(transactionId);
      }
    });
  }, []);

  return null;
}

function App() {
  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <SessionProvider>
          <StatusBar barStyle="dark-content" />
          <NotificationRouter />
          <RootNavigator />
        </SessionProvider>
      </QueryClientProvider>
    </SafeAreaProvider>
  );
}

export default App;
