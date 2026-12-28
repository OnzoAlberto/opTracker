import { Card } from './models';
import { mergeCard } from './card-merge';

const v = (imageId: string) => ({ imageId, label: imageId, rarity: '', image: '', price: 1, est: false });
const card = (code: string, ids: string[]): Card => ({ code, name: code, type: '', color: '', cost: '', power: '', counter: '', attribute: '', subTypes: '', versions: ids.map(v) });

describe('mergeCard', () => {
  const sets = [{ cards: [card('OP09-118', ['OP09-118', 'OP09-118_p1'])] }, { cards: [card('OP09-118', ['OP09-118_p2']), card('OP09-119', ['OP09-119'])] }];

  it('riunisce le versioni di tutti i set in cui compare il codice', () => {
    expect(mergeCard(sets, 'op09-118')?.versions.map((x) => x.imageId)).toEqual(['OP09-118', 'OP09-118_p1', 'OP09-118_p2']);
  });

  it('non modifica i set originali', () => {
    mergeCard(sets, 'OP09-118');
    expect(sets[0].cards[0].versions.length).toBe(2);
  });

  it('restituisce null per un codice sconosciuto', () => {
    expect(mergeCard(sets, 'OP01-001')).toBeNull();
  });
});
