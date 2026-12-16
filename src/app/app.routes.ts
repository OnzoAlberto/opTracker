import { Routes } from '@angular/router';
import { Collection } from './features/collection/collection';
import { Decks } from './features/decks/decks';
import { Portfolio } from './features/portfolio/portfolio';
import { Top } from './features/top/top';
import { Wishlist } from './features/wishlist/wishlist';

export const VIEWS = ['collection', 'decks', 'top', 'wishlist', 'portfolio'] as const;
export type View = (typeof VIEWS)[number];

const BRAND = 'One Piece Collection';

/** una route per sezione: la collezione resta sulla home (/), così i link /?set=OP01 e il canonical non cambiano */
export const routes: Routes = [
  { path: '', component: Collection, title: BRAND },
  { path: 'collection', redirectTo: '' },
  { path: 'decks', component: Decks, title: `Decks | ${BRAND}` },
  { path: 'top', component: Top, title: `Top decks | ${BRAND}` },
  { path: 'wishlist', component: Wishlist, title: `Wishlist | ${BRAND}` },
  { path: 'portfolio', component: Portfolio, title: `Portfolio | ${BRAND}` },
  { path: '**', redirectTo: '' },
];

/** sezione attiva a partire dall'indirizzo corrente */
export function viewOf(url: string): View {
  const first = url.split(/[?#]/)[0].split('/')[1] ?? '';
  return (VIEWS as readonly string[]).includes(first) ? (first as View) : 'collection';
}
