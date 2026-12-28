// Use the currency's Intl minor-unit scale, without floating-point parsing of user amounts.
export function currencyDigits(currency: string): number {
  if (!/^[A-Z]{3}$/.test(currency)) throw new Error('Enter a three-letter currency code.');
  return (
    new Intl.NumberFormat('en-GB', { style: 'currency', currency }).resolvedOptions()
      .maximumFractionDigits ?? 2
  );
}
export function priceText(minor: number | string | null, currency: string): string {
  if (minor === null) return '';
  const digits = currencyDigits(currency);
  const raw = String(minor).padStart(digits + 1, '0');
  return digits ? raw.slice(0, -digits) + '.' + raw.slice(-digits) : raw;
}
export function parsePrice(value: string, currency: string): number | null {
  if (!value.trim()) return null;
  const digits = currencyDigits(currency);
  if (!/^\d+(?:\.\d+)?$/.test(value))
    throw new Error('Enter a nonnegative price using a decimal point, without commas.');
  const [whole, fraction = ''] = value.split('.');
  if (fraction.length > digits)
    throw new Error('This currency allows ' + digits + ' decimal places.');
  const minor = BigInt(whole) * 10n ** BigInt(digits) + BigInt(fraction.padEnd(digits, '0') || '0');
  if (minor > BigInt(Number.MAX_SAFE_INTEGER))
    throw new Error('The price is too large to edit safely.');
  return Number(minor);
}
