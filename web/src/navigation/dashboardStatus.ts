export const DASHBOARD_STATUS_EVENT = 'payping-dashboard-status';

export function pressDashboardStatus(): void {
  window.dispatchEvent(new Event(DASHBOARD_STATUS_EVENT));
}
