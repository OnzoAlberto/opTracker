import { TopRow } from './models';

/** 'spicy' = mazzi di nicchia che comunque danno buoni risultati */
export type Tier = 'S' | 'A' | 'B' | 'C' | 'spicy';
export const TIERS: Tier[] = ['S', 'A', 'B', 'C', 'spicy'];

/** giocatori minimi per assegnare un tier: sotto questa soglia i dati non bastano */
export const MIN_PLAYERS = 20;
/** peso della media nella correzione bayesiana: equivale a "K giocatori medi" aggiunti a ogni leader */
const PRIOR = 40;
/** quota di giocatori oltre la quale la presenza non dà più punti */
export const SHARE_CAP = 12;
/** punteggio minimo per tier (il resto è C) */
export const THRESHOLDS = { S: 75, A: 58, B: 40 };
/** regola dei mazzi spicy: poco giocati ma con risultati sopra la media (solo per chi sarebbe in C o senza tier) */
export const SPICY = { maxShare: 3, minPlayers: 10, minCut: 2 };

export interface TierEntry {
  row: TopRow;
  /** quota di giocatori tra i soli leader (le voci "Other" non contano) */
  share: number;
  /** conversione al top cut rispetto alla media, corretta per i pochi dati: 1 = nella media */
  perf: number;
  /** da 0 a 100 */
  score: number;
  /** null = pochi dati */
  tier: Tier | null;
}

/** solo i codici dei leader (es. OP09-042): "Other" e simili non sono leader */
export const isLeaderCode = (c: string) => /^[A-Z]{1,4}\d*-\d{3}$/i.test(c.trim());

export function tierOf(score: number): Tier {
  return score >= THRESHOLDS.S ? 'S' : score >= THRESHOLDS.A ? 'A' : score >= THRESHOLDS.B ? 'B' : 'C';
}

/**
 * Tier list dai risultati dei tornei. Il punteggio (0–100) somma:
 * - 60 punti dalla conversione al top cut rispetto alla media (max a 2×), corretta con una media bayesiana per chi ha pochi giocatori;
 * - 40 punti dalla quota di giocatori con quel leader (max al SHARE_CAP %).
 * Risultato ordinato per punteggio; i leader con meno di MIN_PLAYERS giocatori restano senza tier.
 * Tier spicy: chi sarebbe in C (o senza tier) ma ha quota sotto SPICY.maxShare %, almeno SPICY.minPlayers giocatori,
 * almeno SPICY.minCut top cut e una conversione al top cut (senza correzione) sopra la media.
 */
export function rateTiers(rows: TopRow[]): TierEntry[] {
  const leaders = rows.filter((r) => isLeaderCode(r.code) && r.players > 0);
  const players = leaders.reduce((a, r) => a + r.players, 0);
  const cuts = leaders.reduce((a, r) => a + Math.min(r.topCut, r.players), 0);
  if (!players || !cuts) return [];
  const avg = cuts / players;
  return leaders
    .map((row) => {
      const cut = Math.min(row.topCut, row.players);
      const share = (100 * row.players) / players;
      const perf = (cut + PRIOR * avg) / (row.players + PRIOR) / avg;
      const score = 30 * Math.min(perf, 2) + 40 * Math.min(share / SHARE_CAP, 1);
      const base = row.players >= MIN_PLAYERS ? tierOf(score) : null;
      const spicy =
        (base === null || base === 'C') &&
        share < SPICY.maxShare &&
        row.players >= SPICY.minPlayers &&
        cut >= SPICY.minCut &&
        cut / row.players > avg;
      return { row, share, perf, score, tier: spicy ? ('spicy' as Tier) : base };
    })
    .sort((a, b) => b.score - a.score);
}
