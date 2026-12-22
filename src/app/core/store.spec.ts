import { TestBed } from '@angular/core/testing';
import { RawCard } from './models';
import { Store } from './store';

const card = (over: Partial<RawCard>): RawCard =>
  ({ card_set_id: 'OP01-001', card_image_id: 'OP01-001', card_name: 'Zoro', set_name: 'Romance Dawn', rarity: 'SR', market_price: '2.00', ...over }) as RawCard;

function stubFetch() {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string) => {
      const body = url.includes('auth/config') ? { enabled: false, url: '', anonKey: '' } : url.endsWith('catalog') || url.endsWith('decks') || url.endsWith('snapshots') ? [] : {};
      return new Response(JSON.stringify(body), { status: 200, headers: { 'content-type': 'application/json' } });
    }),
  );
}

describe('Store', () => {
  let store: Store;

  beforeEach(() => {
    localStorage.clear();
    stubFetch();
    TestBed.configureTestingModule({});
    store = TestBed.inject(Store);
  });

  afterEach(() => vi.unstubAllGlobals());

  describe('avvisi di prezzo', () => {
    it('segnala le carte della wishlist con prezzo alla soglia o sotto', () => {
      store.catalog.set([
        card({ card_image_id: 'OP01-001', card_set_id: 'OP01-001', market_price: '2.00' }),
        card({ card_image_id: 'OP01-002', card_set_id: 'OP01-002', market_price: '5.00' }),
        card({ card_image_id: 'OP01-003', card_set_id: 'OP01-003', market_price: '1.00' }),
      ]);
      store.wishlist.set({ 'OP01-001': 1, 'OP01-002': 1, 'OP01-003': 1 });
      store.alerts.set({ 'OP01-001': 2, 'OP01-002': 3 });
      expect(store.alertHits()).toEqual(['OP01-001']);
    });

    it('ignora le carte fuori dalla wishlist e le soglie vuote', () => {
      store.catalog.set([card({ market_price: '1.00' })]);
      store.alerts.set({ 'OP01-001': 5 });
      expect(store.alertHits()).toEqual([]);
      store.wishlist.set({ 'OP01-001': 1 });
      store.alerts.set({});
      expect(store.alertHits()).toEqual([]);
    });
  });

  describe('parseDeck', () => {
    it('legge righe nei formati "4xOP01-001", "4 OP01-001" e "4×OP01-001"', () => {
      expect(store.parseDeck('4xOP01-001\n3 OP01-002\n2×OP01-003')).toEqual([
        { code: 'OP01-001', qty: 4 },
        { code: 'OP01-002', qty: 3 },
        { code: 'OP01-003', qty: 2 },
      ]);
    });

    it('somma le righe ripetute e mette i codici in maiuscolo', () => {
      expect(store.parseDeck('2xop01-001\n1xOP01-001')).toEqual([{ code: 'OP01-001', qty: 3 }]);
    });

    it('ignora righe senza codice e accetta CRLF', () => {
      expect(store.parseDeck('Leader\r\n1xST01-001\r\n\r\ntesto libero')).toEqual([{ code: 'ST01-001', qty: 1 }]);
    });

    it('un testo vuoto dà un mazzo vuoto', () => {
      expect(store.parseDeck('')).toEqual([]);
    });
  });

  describe('prezzi', () => {
    it('senza CardTrader usa il prezzo optcgapi in dollari', () => {
      expect(store.ctActive()).toBe(false);
      expect(store.priceOf('OP01-001', '2.50')).toBe(2.5);
      expect(store.money(2.5)).toBe('$2.50');
    });

    it('con CardTrader usa il prezzo in euro e stima quello mancante', () => {
      store.ct.set({ updatedAt: null, currency: 'EUR', prices: { 'OP01-001': 1.2 } });
      expect(store.priceOf('OP01-001', '2.50')).toBe(1.2);
      expect(store.priceOf('OP01-002', '10')).toBeCloseTo(8.6);
      expect(store.priceEst('OP01-002')).toBe(true);
      expect(store.priceEst('OP01-001')).toBe(false);
      expect(store.money(1234.5)).toBe('€1,234.50');
    });

    it('un prezzo non valido vale zero', () => {
      expect(store.priceOf('X', null)).toBe(0);
      expect(store.priceOf('X', 'abc')).toBe(0);
    });
  });

  describe('dati delle carte con versioni incomplete', () => {
    it('colore e tipo si prendono dalla prima versione che li ha, anche se non è la prima', () => {
      store.catalog.set([
        card({ card_image_id: 'OP01-001_p1', card_color: '', card_type: '' }),
        card({ card_color: 'Green Red', card_type: 'Leader' }),
      ]);
      const c = store.sets()[0].cards[0];
      expect(c.color).toBe('Green Red');
      expect(c.type).toBe('Leader');
    });

    it('una versione promo in un altro set eredita il colore dalla carta originale', () => {
      store.catalog.set([
        card({ card_set_id: 'ST13-003', card_image_id: 'ST13-003', set_name: 'Ultra Deck', card_color: 'Yellow', card_type: 'Character' }),
        card({ card_set_id: 'ST13-003', card_image_id: 'ST13-003_p1', set_name: 'Promotion Pack', card_color: '', card_type: '' }),
      ]);
      const cards = store.sets().flatMap((s) => s.cards).filter((c) => c.code === 'ST13-003');
      expect(cards.length).toBeGreaterThan(0);
      expect(cards.every((c) => c.color === 'Yellow' && c.type === 'Character')).toBe(true);
    });

    it('un colore non valido nel catalogo non viene usato', () => {
      store.catalog.set([card({ card_color: 'Character' })]);
      expect(store.sets()[0].cards[0].color).toBe('');
    });
  });

  describe('immagine alternativa', () => {
    it('sceglie la parallel (_p1) prima delle altre varianti, mai la promo, e niente se non esiste', () => {
      store.catalog.set([
        card({ card_image: 'base.png' }),
        card({ card_image_id: 'OP01-001_pr1', card_image: 'promo.png' }),
        card({ card_image_id: 'OP01-001_p2', card_image: 'p2.png' }),
        card({ card_image_id: 'OP01-001_p1', card_image: 'p1.png' }),
        card({ card_set_id: 'OP01-002', card_image_id: 'OP01-002', card_image: 'solo-base.png' }),
      ]);
      expect(store.altImageByCode().get('OP01-001')).toBe('p1.png');
      expect(store.altImageByCode().has('OP01-002')).toBe(false);
    });
  });

  describe('codici non leader', () => {
    it('contiene i codici noti al catalogo solo come carte non Leader', () => {
      store.catalog.set([
        card({ card_set_id: 'OP17-049', card_image_id: 'OP17-049', card_type: 'Character' }),
        card({ card_set_id: 'OP17-099', card_image_id: 'OP17-099', card_type: 'Leader' }),
        card({ card_set_id: 'OP17-099', card_image_id: 'OP17-099_p1', card_type: 'Leader' }),
      ]);
      expect(store.nonLeaderCodes().has('OP17-049')).toBe(true);
      expect(store.nonLeaderCodes().has('OP17-099')).toBe(false);
      expect(store.nonLeaderCodes().has('ST38-001')).toBe(false);
    });
  });

  describe('collezione', () => {
    beforeEach(() => {
      store.catalog.set([card({}), card({ card_image_id: 'OP01-001_p1', market_price: '9.00' }), card({ card_set_id: 'OP01-002', card_image_id: 'OP01-002', card_name: 'Nami' })]);
    });

    it('setQty aggiunge, aggiorna e rimuove le copie', () => {
      store.setQty('OP01-001', 2);
      expect(store.qty('OP01-001')).toBe(2);
      store.setQty('OP01-001', 3);
      expect(store.qty('OP01-001')).toBe(3);
      store.setQty('OP01-001', 0);
      expect(store.qty('OP01-001')).toBe(0);
      expect(store.collection()).toEqual({});
    });

    it('setQty registra il prezzo d’acquisto alla prima copia e lo toglie a zero copie', () => {
      store.setQty('OP01-001', 1);
      expect(store.holdings()['OP01-001']).toBeDefined();
      store.setQty('OP01-001', 0);
      expect(store.holdings()['OP01-001']).toBeUndefined();
    });

    it('ownedByCode somma le copie di tutte le versioni dello stesso codice', () => {
      store.setQty('OP01-001', 2);
      store.setQty('OP01-001_p1', 1);
      expect(store.ownedByCode().get('OP01-001')).toBe(3);
    });

    it('setWanted gestisce la wishlist', () => {
      store.setWanted('OP01-002', 2);
      expect(store.wanted('OP01-002')).toBe(2);
      store.setWanted('OP01-002', 0);
      expect(store.wishlist()).toEqual({});
    });

    it('ogni modifica viene inviata al backend', async () => {
      store.setQty('OP01-001', 2);
      await new Promise((r) => setTimeout(r));
      const calls = (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls.map((c) => c[0] as string);
      expect(calls).toContain('/api/collection/OP01-001');
    });
  });

  describe('compare', () => {
    beforeEach(() => {
      store.catalog.set([card({}), card({ card_set_id: 'OP01-002', card_image_id: 'OP01-002', card_name: 'Nami', market_price: '1.00' })]);
      store.collection.set({ 'OP01-001': 3 });
    });

    it('calcola copie mancanti e costo', () => {
      const r = store.compare('4xOP01-001\n2xOP01-002');
      expect(r.need).toBe(6);
      expect(r.have).toBe(3);
      expect(r.missing).toBe(3);
      expect(r.cost).toBeCloseTo(1 * 2 + 2 * 1);
      expect(r.rows[0]).toMatchObject({ code: 'OP01-001', owned: 3, missing: 1, known: true, name: 'Zoro' });
    });

    it('segnala i codici sconosciuti', () => {
      const r = store.compare('1xZZ99-999');
      expect(r.rows[0]).toMatchObject({ known: false, owned: 0, missing: 1, price: 0 });
    });
  });

  describe('sets', () => {
    it('ordina i set dal più recente: prima gli OP (OP18, OP17…), poi EB, PRB, ST', () => {
      store.catalog.set(['OP01', 'OP10', 'OP02', 'ST01', 'EB01', 'ST10'].map((k) => card({ card_set_id: `${k}-001`, card_image_id: `${k}-001` })));
      expect(store.sets().map((s) => s.key)).toEqual(['OP10', 'OP02', 'OP01', 'EB01', 'ST10', 'ST01']);
    });


    it('raggruppa le carte per set e ordina codici e versioni', () => {
      store.catalog.set([
        card({ card_set_id: 'OP01-010', card_image_id: 'OP01-010' }),
        card({ card_set_id: 'OP01-002', card_image_id: 'OP01-002' }),
        card({ card_set_id: 'OP01-002', card_image_id: 'OP01-002_p1' }),
      ]);
      const [set] = store.sets();
      expect(set.key).toBe('OP01');
      expect(set.label).toBe('OP-01');
      expect(set.cards.map((c) => c.code)).toEqual(['OP01-002', 'OP01-010']);
      expect(set.cards[0].versions.map((v) => v.imageId)).toEqual(['OP01-002', 'OP01-002_p1']);
    });

    it('toglie il suffisso "(Parallel)" dal nome della carta', () => {
      store.catalog.set([card({ card_name: 'Zoro (Parallel)' })]);
      expect(store.nameByCode().get('OP01-001')).toBe('Zoro');
    });

    it('priceByCode prende il prezzo più basso', () => {
      store.catalog.set([card({ market_price: '5' }), card({ card_image_id: 'OP01-001_p1', market_price: '2' })]);
      expect(store.priceByCode().get('OP01-001')).toBe(2);
    });
  });

  it('setKeep limita il valore tra 0 e 10 e lo salva', () => {
    store.setKeep(99);
    expect(store.keep()).toBe(10);
    store.setKeep(-3);
    expect(store.keep()).toBe(0);
    store.setKeep(2.6);
    expect(store.keep()).toBe(3);
    expect(localStorage.getItem('optcg.keep')).toBe('3');
  });
});
