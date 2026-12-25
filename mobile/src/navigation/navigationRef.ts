import { createNavigationContainerRef } from '@react-navigation/native';
import type { RootStackParamList } from './types';

export const navigationRef = createNavigationContainerRef<RootStackParamList>();

let pendingTransactionId: string | null = null;

export function queueTransactionNavigation(transactionId: string): void {
  pendingTransactionId = transactionId;
  openPendingTransaction();
}

export function openPendingTransaction(): void {
  if (!pendingTransactionId || !navigationRef.isReady()) {
    return;
  }
  const transactionId = pendingTransactionId;
  pendingTransactionId = null;
  navigationRef.navigate('TransactionDetail', { transactionId });
}
