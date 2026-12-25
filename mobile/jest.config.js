const rnPreset = require('@react-native/jest-preset');

const extraPackages =
  '@react-navigation|react-native-screens|react-native-safe-area-context|react-native-gesture-handler|@tanstack';

module.exports = {
  preset: '@react-native/jest-preset',
  setupFiles: [...(rnPreset.setupFiles ?? []), './jest.setup.js'],
  transformIgnorePatterns: [
    `node_modules/(?!((jest-)?react-native|@react-native(-community)?|${extraPackages})/)`,
  ],
};
