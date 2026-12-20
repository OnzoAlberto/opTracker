import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Card, CardSet } from '../../core/models';
import { Store } from '../../core/store';
import { Collection } from './collection';

const card = (code: string, over: Partial<Card>, rarities = ['C']): Card => ({
  code,
  name: code,
  type: 'CHARACTER',
  color: 'Red',
  cost: '3',
  power: '5000',
  counter: '1000',
  attribute: 'Slash',
  subTypes: 'Straw Hat Crew',
  versions: rarities.map((r, i) => ({ imageId: `${code}_${i}`, label: '', rarity: r, image: '', price: 0 })),
  ...over,
});

beforeEach(() => {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
});

function make(cards: Card[], owned: Record<string, number> = {}) {
  const set: CardSet = { key: 'OP01', label: 'OP01', name: 'Romance Dawn', cards };
  const store = { sets: signal([set]), collection: signal(owned) } as unknown as Store;
  return TestBed.runInInjectionContext(() => new Collection(store));
}

const codes = (c: Collection) => c.cards().map((x) => x.code);

describe('filtri della collezione (scelta multipla)', () => {
  const cards = [
    card('A', { color: 'Red', type: 'LEADER', cost: '5' }),
    card('B', { color: 'Green', type: 'CHARACTER', cost: '2' }),
    card('C', { color: 'Blue', type: 'EVENT', cost: '2', attribute: 'Strike' }),
    card('D', { color: 'Green Red', type: 'CHARACTER', cost: '4', attribute: 'Slash/Strike' }),
  ];

  it('senza filtri mostra tutto', () => {
    expect(codes(make(cards))).toEqual(['A', 'B', 'C', 'D']);
  });

  it('le opzioni colore sono sempre i sei colori, anche se il set ne ha meno o ha dati strani', () => {
    const all = ['Red', 'Green', 'Blue', 'Purple', 'Black', 'Yellow'];
    expect(make(cards).options().colors).toEqual(all);
    expect(make([card('E', { color: 'Character' }), card('F', { color: '' })]).options().colors).toEqual(all);
  });

  it('più colori nello stesso filtro si sommano (rosso e verde)', () => {
    const c = make(cards);
    c.fColor.set(['Red', 'Green']);
    expect(codes(c)).toEqual(['A', 'B', 'D']);
  });

  it('un solo colore include anche le carte bicolore', () => {
    const c = make(cards);
    c.fColor.set(['Green']);
    expect(codes(c)).toEqual(['B', 'D']);
  });

  it('filtri diversi si combinano tra loro', () => {
    const c = make(cards);
    c.fColor.set(['Red', 'Green']);
    c.fType.set(['CHARACTER']);
    expect(codes(c)).toEqual(['B', 'D']);
    c.fCost.set(['2', '5']);
    expect(codes(c)).toEqual(['B']);
  });

  it('attributo: basta uno tra quelli scelti, anche su carte con più attributi', () => {
    const c = make(cards);
    c.fAttr.set(['Strike']);
    expect(codes(c)).toEqual(['C', 'D']);
  });

  it('rarità multiple filtrano le versioni', () => {
    const c = make([card('A', {}, ['C', 'SR', 'SEC']), card('B', {}, ['L'])]);
    c.fRarity.set(['SR', 'L']);
    expect(c.cards().map((x) => [x.code, x.versions.map((v) => v.rarity)])).toEqual([
      ['A', ['SR']],
      ['B', ['L']],
    ]);
  });

  it('"Azzera filtri" li svuota tutti', () => {
    const c = make(cards);
    c.fColor.set(['Red']);
    c.fArch.set('straw');
    expect(c.filtersActive()).toBe(true);
    c.resetFilters();
    expect(c.filtersActive()).toBe(false);
    expect(c.fColor()).toEqual([]);
    expect(codes(c)).toHaveLength(4);
  });
});
