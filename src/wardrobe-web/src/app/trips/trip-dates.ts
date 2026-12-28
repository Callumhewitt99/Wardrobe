const short = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', day: 'numeric', month: 'short' });
const long = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'UTC',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
});
const weekday = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', weekday: 'short' });

function calendarDate(value: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000') || value === '0001-01-01')
    return null;
  const date = new Date(value + 'T00:00:00Z');
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === value ? date : null;
}

export function isCalendarDate(value: unknown): value is string {
  return typeof value === 'string' && calendarDate(value) !== null;
}
export function calendarDays(start: string, end: string): number | null {
  const first = calendarDate(start);
  const last = calendarDate(end);
  return first && last ? (last.getTime() - first.getTime()) / 86400000 + 1 : null;
}
export function shortDate(value: string): string {
  const date = calendarDate(value);
  return date ? short.format(date) : value;
}
export function longDate(value: string): string {
  const date = calendarDate(value);
  return date ? long.format(date) : value;
}
export function weekdayDate(value: string): string {
  const date = calendarDate(value);
  return date ? weekday.format(date) : '';
}
