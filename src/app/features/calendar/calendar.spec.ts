import { describe, expect, it } from 'vitest';
import { CalRow, splitRows } from './calendar';

const row = (date: string, title = date): CalRow => ({ date, title, icon: '', sub: '', url: '', event: null });

describe('calendario', () => {
  it('separa prossimi (dal più vicino) e passati (dal più recente), oggi conta come prossimo', () => {
    const { upcoming, past } = splitRows([row('2026-12-01'), row('2026-12-20'), row('2027-01-10'), row('2026-12-25'), row('2026-11-01')], '2026-12-20');

    expect(upcoming.map((r) => r.date)).toEqual(['2026-12-20', '2026-12-25', '2027-01-10']);
    expect(past.map((r) => r.date)).toEqual(['2026-12-01', '2026-11-01']);
  });
});
