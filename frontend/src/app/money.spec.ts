import { formatMoney, majorInput, parseMinorUnits } from './money';

describe('money conversion', () => {
  it('converts decimal strings into exact integer amounts', () => {
    expect(parseMinorUnits('1500.50')).toBe(150050);
    expect(parseMinorUnits('0.29')).toBe(29);
    expect(parseMinorUnits('0')).toBe(0);
    expect(parseMinorUnits('10000000000.00')).toBe(1_000_000_000_000);
  });

  it('rejects invalid syntax, excessive precision and overflow', () => {
    for (const invalid of ['', '-1', '1e3', '1,000', '0.001', '10000000000.01']) {
      expect(parseMinorUnits(invalid)).toBeNull();
    }
  });

  it('distinguishes missing and zero amounts and formats currencies', () => {
    expect(majorInput(null)).toBe('');
    expect(formatMoney(null, 'MYR')).toBe('—');
    expect(formatMoney(0, 'MYR')).toBe('MYR 0.00');
    expect(formatMoney(150050, 'SGD')).toBe('SGD 1,500.50');
  });
});
