import { describe, expect, it } from 'vitest';
import { fromBerlinInput, toBerlinInput } from '../lib/berlinTime';

describe('Berlin time inputs', () => {
  it('converts winter and summer wall-clock times to UTC', () => {
    expect(fromBerlinInput('2026-12-27T10:00')).toBe('2026-12-27T09:00:00.000Z'); // CET, UTC+1
    expect(fromBerlinInput('2026-07-01T10:00')).toBe('2026-07-01T08:00:00.000Z'); // CEST, UTC+2
  });

  it('formats UTC instants as Berlin wall-clock values', () => {
    expect(toBerlinInput('2026-12-27T09:00:00Z')).toBe('2026-12-27T10:00');
    expect(toBerlinInput('2026-07-01T22:30:00Z')).toBe('2026-07-02T00:30');
  });

  it('round-trips around the daylight-saving switch', () => {
    for (const value of ['2026-03-29T01:30', '2026-03-29T03:30', '2026-10-25T01:00', '2026-10-25T04:00']) {
      expect(toBerlinInput(fromBerlinInput(value))).toBe(value);
    }
  });

  it('handles empty input', () => {
    expect(fromBerlinInput('')).toBeNull();
    expect(toBerlinInput(null)).toBe('');
  });
});
