type StatusPressHandler = () => void;

let statusPressHandler: StatusPressHandler | null = null;

export function setDashboardStatusPressHandler(handler: StatusPressHandler | null): void {
  statusPressHandler = handler;
}

export function pressDashboardStatus(): void {
  statusPressHandler?.();
}
