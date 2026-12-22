/** Immagine condivisibile di un mazzo: intestazione col leader, griglia di carte con le copie e il codice sotto. */

export interface DeckImageCard {
  code: string;
  qty: number;
  type: string;
  cost: number;
  imageId: string;
}

export type CardPicture = ImageBitmap | HTMLImageElement | null;

export const COLS = 6;
export const CARD_W = 200;
export const CARD_H = 280;
export const GAP = 14;
export const PAD = 22;
export const HEAD = 150;
export const LABEL = 30;
export const FOOT = 34;

const natural = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });

/** leader per primo, poi per costo crescente e per codice */
export function sortDeckCards<T extends Pick<DeckImageCard, 'code' | 'type' | 'cost'>>(cards: readonly T[]): T[] {
  const isLeader = (c: T) => c.type.toLowerCase() === 'leader';
  return [...cards].sort((a, b) => Number(isLeader(b)) - Number(isLeader(a)) || a.cost - b.cost || natural(a.code, b.code));
}

export interface Cell { x: number; y: number }

/** misure dell'immagine e posizione di ogni carta (in alto a sinistra) */
export function layout(count: number): { width: number; height: number; cells: Cell[] } {
  const rows = Math.max(1, Math.ceil(count / COLS));
  const width = PAD * 2 + COLS * CARD_W + (COLS - 1) * GAP;
  const height = HEAD + PAD + rows * (CARD_H + LABEL + GAP) + FOOT;
  const cells = Array.from({ length: count }, (_, i) => ({
    x: PAD + (i % COLS) * (CARD_W + GAP),
    y: HEAD + PAD + Math.floor(i / COLS) * (CARD_H + LABEL + GAP),
  }));
  return { width, height, cells };
}

/** nome file sicuro a partire dal nome del mazzo */
export const imageFileName = (name: string): string => `${(name.replace(/[^A-Za-z0-9 ._-]+/g, '').trim() || 'mazzo').slice(0, 60)}.jpg`;

/** esegue al massimo `limit` caricamenti alla volta, mantenendo l'ordine dei risultati */
export async function loadAll<T, R>(items: readonly T[], limit: number, fn: (item: T) => Promise<R>): Promise<R[]> {
  const out = new Array<R>(items.length);
  let next = 0;
  const worker = async () => {
    while (next < items.length) {
      const i = next++;
      out[i] = await fn(items[i]);
    }
  };
  await Promise.all(Array.from({ length: Math.min(limit, items.length) }, worker));
  return out;
}

function roundRect(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, r: number) {
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.arcTo(x + w, y, x + w, y + h, r);
  ctx.arcTo(x + w, y + h, x, y + h, r);
  ctx.arcTo(x, y + h, x, y, r);
  ctx.arcTo(x, y, x + w, y, r);
  ctx.closePath();
}

export interface DeckImageOptions {
  title: string;
  subtitle: string;
  site: string;
  cards: readonly DeckImageCard[];
  /** immagine della carta (o null se non disponibile) */
  load: (imageId: string) => Promise<CardPicture>;
}

/** disegna l'immagine del mazzo e la restituisce come JPEG */
export async function renderDeckImage(o: DeckImageOptions): Promise<Blob> {
  const cards = sortDeckCards(o.cards);
  const pics = await loadAll(cards, 6, (c) => o.load(c.imageId).catch(() => null));
  const { width, height, cells } = layout(cards.length);
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (!ctx) throw new Error('canvas');

  ctx.fillStyle = '#12172b';
  ctx.fillRect(0, 0, width, height);

  // intestazione: illustrazione del leader, sfumatura scura da sinistra, titolo
  const leaderIdx = cards.findIndex((c) => c.type.toLowerCase() === 'leader');
  const art = leaderIdx >= 0 ? pics[leaderIdx] : null;
  ctx.fillStyle = '#7a1f2b';
  ctx.fillRect(0, 0, width, HEAD);
  if (art) {
    const w = art.width;
    const h = art.height;
    const scale = width / w;
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, 0, width, HEAD);
    ctx.clip();
    ctx.drawImage(art, 0, -(h * scale - HEAD) * 0.2, w * scale, h * scale);
    ctx.restore();
  }
  const g = ctx.createLinearGradient(0, 0, width, 0);
  g.addColorStop(0, 'rgba(18,23,43,.96)');
  g.addColorStop(0.55, 'rgba(18,23,43,.75)');
  g.addColorStop(1, 'rgba(18,23,43,.35)');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, width, HEAD);

  ctx.textBaseline = 'alphabetic';
  ctx.fillStyle = '#ffffff';
  ctx.font = '700 44px system-ui, sans-serif';
  ctx.fillText(o.title.slice(0, 40), PAD, 72, width - PAD * 2);
  ctx.fillStyle = '#f5b942';
  ctx.font = '600 22px system-ui, sans-serif';
  ctx.fillText(o.subtitle.slice(0, 80), PAD, 112, width - PAD * 2);

  // carte
  cards.forEach((c, i) => {
    const { x, y } = cells[i];
    const pic = pics[i];
    ctx.save();
    roundRect(ctx, x, y, CARD_W, CARD_H, 10);
    ctx.clip();
    if (pic) ctx.drawImage(pic, x, y, CARD_W, CARD_H);
    else {
      ctx.fillStyle = '#1e2340';
      ctx.fillRect(x, y, CARD_W, CARD_H);
      ctx.fillStyle = '#8e96b8';
      ctx.font = '600 24px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(c.code, x + CARD_W / 2, y + CARD_H / 2);
      ctx.textAlign = 'left';
    }
    ctx.restore();

    // copie in alto a destra
    const bx = x + CARD_W - 52;
    const by = y + 8;
    ctx.fillStyle = 'rgba(10,12,24,.9)';
    roundRect(ctx, bx, by, 44, 44, 8);
    ctx.fill();
    ctx.fillStyle = '#ffffff';
    ctx.font = '700 28px system-ui, sans-serif';
    ctx.textAlign = 'center';
    ctx.fillText(String(c.qty), bx + 22, by + 32);

    // codice sotto
    ctx.fillStyle = '#e8eaf6';
    ctx.font = '600 19px system-ui, sans-serif';
    ctx.fillText(c.code, x + CARD_W / 2, y + CARD_H + 22);
    ctx.textAlign = 'left';
  });

  ctx.fillStyle = '#8e96b8';
  ctx.font = '500 16px system-ui, sans-serif';
  ctx.textAlign = 'right';
  ctx.fillText(o.site, width - PAD, height - 12);
  ctx.textAlign = 'left';

  return new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('blob'))), 'image/jpeg', 0.92));
}
