import { CARD_FIELDS } from './admin-catalog';
import { EN } from '../../core/i18n/en';

describe('admin catalog', () => {
  it('i campi modificabili sono quelli del catalogo, senza codici e prezzo', () => {
    const keys = CARD_FIELDS.map((f) => f.key);
    expect(keys).toContain('card_name');
    expect(keys).not.toContain('card_image_id');
    expect(keys).not.toContain('card_set_id');
    expect(keys).not.toContain('market_price');
    expect(new Set(keys).size).toBe(keys.length);
  });

  it('ogni etichetta ha la traduzione', () => {
    for (const f of CARD_FIELDS) expect(EN[f.label], f.label).toBeTruthy();
  });
});
