import { findCurrency } from '@/lib/currencies'

/** An amount with the currency's own number of decimals, without the currency code: 49.00, 9,500. */
export function formatAmount(amount: number | string, currency: string) {
  const decimals = findCurrency(currency)?.decimals ?? 2
  return Number(amount).toLocaleString(undefined, { minimumFractionDigits: decimals, maximumFractionDigits: decimals })
}

export function formatMoney(amount: number | string, currency: string) {
  return `${currency} ${formatAmount(amount, currency)}`
}
