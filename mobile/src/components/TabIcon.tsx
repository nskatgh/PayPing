import React from 'react';
import { StyleSheet, View } from 'react-native';

type IconProps = {
  color: string;
  focused: boolean;
};

export function DashboardTabIcon({ color, focused }: IconProps) {
  return (
    <View style={[styles.grid, focused ? styles.focused : styles.idle]}>
      <View style={[styles.cell, { backgroundColor: color }]} />
      <View style={[styles.cell, { backgroundColor: color }]} />
      <View style={[styles.cell, { backgroundColor: color }]} />
      <View style={[styles.cell, { backgroundColor: color }]} />
    </View>
  );
}

export function TransactionsTabIcon({ color, focused }: IconProps) {
  return (
    <View style={[styles.list, focused ? styles.focused : styles.idle]}>
      <View style={[styles.line, { backgroundColor: color }]} />
      <View style={[styles.line, { backgroundColor: color }]} />
      <View style={[styles.line, { backgroundColor: color }]} />
    </View>
  );
}

export function SettingsTabIcon({ color, focused }: IconProps) {
  return (
    <View style={[styles.gear, focused ? styles.focused : styles.idle]}>
      <View style={[styles.gearRing, { borderColor: color }]} />
      <View style={[styles.gearDot, { backgroundColor: color }]} />
    </View>
  );
}

const styles = StyleSheet.create({
  grid: {
    width: 22,
    height: 22,
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 3,
  },
  focused: { opacity: 1, transform: [{ scale: 1.08 }] },
  idle: { opacity: 0.72 },
  cell: {
    width: 9,
    height: 9,
    borderRadius: 2,
  },
  list: {
    width: 22,
    height: 22,
    justifyContent: 'center',
    gap: 4,
  },
  line: {
    height: 3,
    borderRadius: 2,
  },
  gear: {
    width: 22,
    height: 22,
    alignItems: 'center',
    justifyContent: 'center',
  },
  gearRing: {
    width: 18,
    height: 18,
    borderRadius: 9,
    borderWidth: 3,
  },
  gearDot: {
    position: 'absolute',
    width: 6,
    height: 6,
    borderRadius: 3,
  },
});
