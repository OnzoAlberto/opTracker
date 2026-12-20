/** Tipi condivisi dell'applicazione (dati del catalogo, collezione, mazzi, top deck). */
export interface RawCard {
  card_set_id: string;
  card_image_id: string;
  card_name: string;
  set_name?: string;
  rarity?: string;
  card_color?: string;
  card_type?: string;
  card_image?: string;
  card_cost?: string | null;
  card_power?: string | null;
  counter_amount?: string | null;
  attribute?: string | null;
  sub_types?: string | null;
  market_price?: string | null;
}

export interface Version {
  imageId: string;
  label: string;
  rarity: string;
  image: string;
  price: number;
  est?: boolean;
}

export interface Card {
  code: string;
  name: string;
  type: string;
  color: string;
  cost: string;
  power: string;
  counter: string;
  attribute: string;
  subTypes: string;
  versions: Version[];
}

export interface CardSet {
  key: string;
  label: string;
  name: string;
  cards: Card[];
}

export interface Holding {
  buy: number;
  since: string;
}

export interface Snapshot {
  date: string;
  value: number;
  cost: number;
  copies: number;
  currency: string;
}

export interface VersionRef {
  imageId: string;
  code: string;
  name: string;
  label: string;
  rarity: string;
  image: string;
  price: number;
  est: boolean;
  setKey: string;
}

export interface PortfolioRow extends VersionRef {
  qty: number;
  buy: number;
  since: string;
  now: number;
  gain: number;
}


export interface TopRow {
  code: string; colors: string[]; players: number; events: number; wins: number; topCut: number; last: string;
  share: number; topCutShare: number; conversion: number;
  /** liste complete disponibili per il leader (assente nei dati di vecchi server) */
  decks?: number;
}
export interface TopMeta { fetchedAt: string; sets: string[]; set: string; size: string; events: number; players: number; rows: TopRow[] }
export interface TopDetail {
  fetchedAt: string; decks: number;
  core: { code: string; pct: number; qty: number }[];
  results: { tournament: string; date: string; players: number; place: number; player: string; text: string; source?: string }[];
}

/** apertura di buste registrata dall'utente */
export interface Opening {
  id: string;
  date: string;
  set: string;
  packs: number;
  spent: number;
  note: string;
}

export interface Deck {
  id: string;
  name: string;
  list: string;
}

export interface DeckLine {
  code: string;
  qty: number;
}

export interface CompareRow {
  code: string;
  name: string;
  need: number;
  owned: number;
  missing: number;
  known: boolean;
  price: number;
}

/** campo toccato a mano di una carta del catalogo (sezione admin) */
export interface AdminField {
  field: string;
  mine: string | null;
  api: string | null;
  conflict: boolean;
}

/** carta creata o modificata a mano */
export interface AdminCard {
  imageId: string;
  setId: string | null;
  name: string | null;
  setName: string | null;
  custom: boolean;
  fields: AdminField[];
}

/** uso di una carta nelle liste dei tornei (Egman) */
export interface CardUsage {
  fetchedAt: string; set: string; sets: string[]; total: number; decks: number; pct: number;
  leaders: { code: string; decks: number; of: number; pct: number }[];
}

/** storico dei prezzi di una carta: una serie per versione (solo i giorni in cui il prezzo è cambiato) */
export interface PriceHistory {
  currency: string;
  versions: { imageId: string; points: { d: string; p: number }[] }[];
}

/** evento del calendario inserito a mano dall'amministratore */
export interface CalEvent { id: string; date: string; title: string; kind: 'set' | 'tournament' | 'other'; url: string }
/** torneo grande recente dai dati pubblici dei tornei */
export interface RecentTournament { date: string; name: string; players: number; winner: string }
export interface CalendarData { events: CalEvent[]; recent: RecentTournament[] }
