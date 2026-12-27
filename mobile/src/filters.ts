export const PERIODS = [
  { label: '7 days', days: 7 },
  { label: '30 days', days: 30 },
  { label: '90 days', days: 90 },
] as const;

export const LIST_PERIODS = [
  { label: '7 days', days: 7 },
  { label: '30 days', days: 30 },
  { label: '90 days', days: 90 },
  { label: 'All', days: null },
] as const;

export const SUPPORTED_BANKS = [
  { label: 'HDFC', value: 'HDFC Bank' },
  { label: 'ICICI', value: 'ICICI Bank' },
  { label: 'SBI', value: 'State Bank of India' },
] as const;

export const SUPPORTED_BANK_NAMES = 'HDFC Bank, ICICI Bank, and State Bank of India';
