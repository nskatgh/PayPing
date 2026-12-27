import React from 'react';
import { Image, StyleSheet, Text, View } from 'react-native';
import { colors, spacing } from '../theme';

const logo = require('../assets/logo.png');

type Props = {
  size?: number;
  showName?: boolean;
};

export function BrandMark({ size = 28, showName = true }: Props) {
  return (
    <View style={styles.row} accessibilityRole="header" accessibilityLabel="PayPing">
      <Image
        source={logo}
        style={size >= 72 ? styles.logoLarge : styles.logo}
        resizeMode="contain"
        accessibilityIgnoresInvertColors
      />
      {showName ? <Text style={styles.name}>PayPing</Text> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
  },
  logo: { width: 28, height: 28 },
  logoLarge: { width: 72, height: 72 },
  name: {
    color: colors.primaryDark,
    fontSize: 20,
    fontWeight: '800',
  },
});
