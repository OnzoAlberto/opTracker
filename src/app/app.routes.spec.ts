import { routes, viewOf, VIEWS } from './app.routes';

describe('route', () => {
  it('ogni sezione ha la sua route con un titolo (la collezione è la home)', () => {
    const paths = routes.map((r) => r.path);
    for (const v of VIEWS.filter((v) => v !== 'collection')) expect(paths).toContain(v);
    expect(routes.find((r) => r.path === '')?.component).toBeDefined();
    expect(routes.filter((r) => r.component).every((r) => !!r.title)).toBe(true);
  });

  it('gli indirizzi sconosciuti tornano alla home', () => {
    expect(routes.at(-1)).toMatchObject({ path: '**', redirectTo: '' });
  });

  it.each([
    ['/', 'collection'],
    ['/?set=OP01', 'collection'],
    ['/collection', 'collection'],
    ['/decks', 'decks'],
    ['/decks?x=1#a', 'decks'],
    ['/top', 'top'],
    ['/wishlist', 'wishlist'],
    ['/portfolio', 'portfolio'],
    ['/boh', 'collection'],
  ])('%s → %s', (url, view) => {
    expect(viewOf(url)).toBe(view);
  });
});
