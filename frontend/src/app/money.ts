export const MAX_MINOR_UNITS = 1_000_000_000_000;

export function parseMinorUnits(input: string): number | null {
  const parts = /^(\d{1,11})(?:\.(\d{1,2}))?$/.exec(input.trim());
  if (!parts) return null;
  const minor = Number(parts[1]) * 100 + Number((parts[2] ?? '').padEnd(2, '0'));
  return minor <= MAX_MINOR_UNITS ? minor : null;
}

export function majorInput(minor: number | null): string {
  if (minor === null) return '';
  return `${Math.trunc(minor / 100)}.${String(minor % 100).padStart(2, '0')}`;
}

export function formatMoney(minor: number | null, currency: string): string {
  if (minor === null) return '—';
  const [whole, fraction] = majorInput(minor).split('.');
  return `${currency} ${Number(whole).toLocaleString('en-US')}.${fraction}`;
}
