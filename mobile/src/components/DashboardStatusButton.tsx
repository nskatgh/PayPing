import React from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useSession } from '../auth/SessionProvider';
import { colors, radii, spacing } from '../theme';

type Props = {
  onPress: () => void;
};

function statusLabel(status: string | undefined): string {
  if (status === 'connected') {
    return 'Connected';
  }
  if (status === 'reconnect_required') {
    return 'Reconnect';
  }
  return 'Disconnected';
}

export function DashboardStatusButton({ onPress }: Props) {
  const { gmail } = useSession();
  const status = gmail?.status;
  const connected = status === 'connected';
  const reconnect = status === 'reconnect_required';

  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={
        connected
          ? 'Gmail connected. Show detection details'
          : `${statusLabel(status)}. Open Gmail connection`
      }
      onPress={onPress}
      style={[
        styles.button,
        connected ? styles.connected : reconnect ? styles.reconnect : styles.disconnected,
      ]}>
      <View
        style={[
          styles.dot,
          connected ? styles.dotConnected : reconnect ? styles.dotReconnect : styles.dotDisconnected,
        ]}
      />
      <Text
        style={[
          styles.label,
          connected ? styles.labelConnected : reconnect ? styles.labelReconnect : styles.labelDisconnected,
        ]}>
        {statusLabel(status)}
      </Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  button: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.xs,
    marginRight: spacing.md,
    borderRadius: radii.pill,
    borderWidth: 1,
    paddingHorizontal: spacing.sm,
    paddingVertical: 6,
  },
  connected: {
    backgroundColor: colors.chip,
    borderColor: colors.primary,
  },
  reconnect: {
    backgroundColor: colors.warningSurface,
    borderColor: '#E6D3A3',
  },
  disconnected: {
    backgroundColor: colors.dangerSurface,
    borderColor: '#E4B4B4',
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  dotConnected: { backgroundColor: colors.primary },
  dotReconnect: { backgroundColor: colors.warning },
  dotDisconnected: { backgroundColor: colors.danger },
  label: { fontSize: 12, fontWeight: '700' },
  labelConnected: { color: colors.primaryDark },
  labelReconnect: { color: colors.warning },
  labelDisconnected: { color: colors.danger },
});
