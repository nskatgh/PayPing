jest.mock('react-native-gesture-handler', () => {
  const View = require('react-native').View;
  return {
    GestureHandlerRootView: View,
    Swipeable: View,
    DrawerLayout: View,
    State: {},
    PanGestureHandler: View,
    BaseButton: View,
    RectButton: View,
    BorderlessButton: View,
  };
});

jest.mock('@react-native-firebase/app', () => ({
  getApp: () => ({}),
}));

jest.mock('@react-native-firebase/auth', () => ({
  getAuth: () => ({ currentUser: null }),
  onAuthStateChanged: (_auth, callback) => {
    callback(null);
    return jest.fn();
  },
  GoogleAuthProvider: { credential: jest.fn() },
  signInWithCredential: jest.fn(),
  signOut: jest.fn(),
  getIdToken: jest.fn(),
}));

jest.mock('@react-native-firebase/messaging', () => ({
  AuthorizationStatus: {
    NOT_DETERMINED: -1,
    DENIED: 0,
    AUTHORIZED: 1,
    PROVISIONAL: 2,
    EPHEMERAL: 3,
  },
  getMessaging: () => ({}),
  getToken: jest.fn(async () => 'test-token'),
  hasPermission: jest.fn(async () => 1),
  onTokenRefresh: () => jest.fn(),
  requestPermission: jest.fn(async () => 1),
  getInitialNotification: jest.fn(async () => null),
  onNotificationOpenedApp: () => jest.fn(),
}));

jest.mock('@react-native-google-signin/google-signin', () => ({
  GoogleSignin: {
    configure: jest.fn(),
    hasPlayServices: jest.fn(async () => true),
    signIn: jest.fn(),
    signOut: jest.fn(),
  },
  isSuccessResponse: jest.fn(() => false),
}));
