type FiltersPressHandler = () => void;

let filtersPressHandler: FiltersPressHandler | null = null;

export function setTransactionsFiltersPressHandler(handler: FiltersPressHandler | null): void {
  filtersPressHandler = handler;
}

export function pressTransactionsFilters(): void {
  filtersPressHandler?.();
}
