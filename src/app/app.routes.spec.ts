import { routes, viewOf, VIEWS } from './app.routes';

describe('route', () => {
  it('ogni sezione ha la sua route con un titolo (la tier list è la home)', () => {
    const paths = routes.map((r) => r.path);
    for (const v of VIEWS.filter((v) => v !== 'tiers')) expect(paths).toContain(v);
    expect(routes.find((r) => r.path === '')?.component).toBeDefined();
    expect(routes.filter((r) => r.component).every((r) => !!r.title)).toBe(true);
  });

  it('/tier-list porta alla home e gli indirizzi sconosciuti pure', () => {
    expect(routes.find((r) => r.path === 'tier-list')).toMatchObject({ redirectTo: '' });
    expect(routes.at(-1)).toMatchObject({ path: '**', redirectTo: '' });
  });

  it.each([
    ['/', 'tiers'],
    ['/?x=1', 'tiers'],
    ['/tier-list', 'tiers'],
    ['/collection', 'collection'],
    ['/collection?set=OP01', 'collection'],
    ['/decks', 'decks'],
    ['/decks?x=1#a', 'decks'],
    ['/top', 'top'],
    ['/top?leader=OP09-042', 'top'],
    ['/wishlist', 'wishlist'],
    ['/portfolio', 'portfolio'],
    ['/openings', 'openings'],
    ['/boh', 'tiers'],
  ])('%s → %s', (url, view) => {
    expect(viewOf(url)).toBe(view);
  });
});
