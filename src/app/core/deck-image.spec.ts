import { CARD_H, CARD_W, COLS, GAP, HEAD, PAD, imageFileName, layout, loadAll, sortDeckCards } from './deck-image';

const c = (code: string, type: string, cost: number) => ({ code, type, cost });

describe('deck-image', () => {
  it('mette il leader per primo, poi ordina per costo e codice', () => {
    const out = sortDeckCards([c('OP01-010', 'Character', 4), c('OP01-002', 'Character', 2), c('ST01-001', 'Leader', 0), c('OP01-003', 'Character', 2)]);
    expect(out.map((x) => x.code)).toEqual(['ST01-001', 'OP01-002', 'OP01-003', 'OP01-010']);
  });

  it('non modifica la lista originale', () => {
    const src = [c('B-2', 'Event', 1), c('A-1', 'Event', 1)];
    sortDeckCards(src);
    expect(src[0].code).toBe('B-2');
  });

  it('dispone le carte su sei colonne e a capo', () => {
    const l = layout(7);
    expect(l.cells[0]).toEqual({ x: PAD, y: HEAD + PAD });
    expect(l.cells[1].x).toBe(PAD + CARD_W + GAP);
    expect(l.cells[COLS].x).toBe(PAD);
    expect(l.cells[COLS].y).toBeGreaterThan(l.cells[0].y + CARD_H);
    expect(l.width).toBe(PAD * 2 + COLS * CARD_W + (COLS - 1) * GAP);
    expect(l.cells.length).toBe(7);
  });

  it('un mazzo vuoto ha comunque una misura valida', () => {
    expect(layout(0).height).toBeGreaterThan(HEAD);
  });

  it('crea un nome file sicuro', () => {
    expect(imageFileName('Vivi: EB03 / "top"')).toBe('Vivi EB03  top.jpg');
    expect(imageFileName('///')).toBe('mazzo.jpg');
  });

  it('carica a gruppi mantenendo l\'ordine dei risultati', async () => {
    let running = 0;
    let peak = 0;
    const out = await loadAll([1, 2, 3, 4, 5, 6, 7], 3, async (n) => {
      running++;
      peak = Math.max(peak, running);
      await new Promise((r) => setTimeout(r, 5));
      running--;
      return n * 2;
    });
    expect(out).toEqual([2, 4, 6, 8, 10, 12, 14]);
    expect(peak).toBeLessThanOrEqual(3);
  });
});
