import type { NavigatorScreenParams } from '@react-navigation/native';

export type TransactionListParams = {
  direction?: string;
  days?: number | null;
};

export type RootStackParamList = {
  SignIn: undefined;
  ConnectGmail: undefined;
  Main: NavigatorScreenParams<MainTabParamList> | undefined;
  TransactionDetail: { transactionId: string };
};

export type MainTabParamList = {
  Dashboard: undefined;
  Transactions: TransactionListParams | undefined;
  Settings: undefined;
};
