/**
 * <input type="datetime-local"> values are wall-clock times without a zone. Staff enter sale
 * times as Berlin time regardless of their device; these helpers convert to/from UTC ISO.
 */
const zone = 'Europe/Berlin';

const formatter = new Intl.DateTimeFormat('en-CA', {
  timeZone: zone,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

function berlinWallClock(date: Date): string {
  const parts = Object.fromEntries(formatter.formatToParts(date).map((p) => [p.type, p.value]));
  return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
}

/** Minutes Berlin is ahead of UTC at the given instant (60 in winter, 120 in summer). */
function offsetMinutes(utcMs: number): number {
  const wall = Date.parse(`${berlinWallClock(new Date(utcMs))}:00Z`);
  return Math.round((wall - Math.floor(utcMs / 60_000) * 60_000) / 60_000);
}

export function toBerlinInput(iso: string | null | undefined): string {
  return iso ? berlinWallClock(new Date(iso)) : '';
}

export function fromBerlinInput(value: string): string | null {
  if (!value) return null;
  const naive = Date.parse(`${value}:00Z`);
  if (Number.isNaN(naive)) return null;
  const firstGuess = naive - offsetMinutes(naive) * 60_000;
  return new Date(naive - offsetMinutes(firstGuess) * 60_000).toISOString();
}
