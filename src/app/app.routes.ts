import { Routes } from '@angular/router';
import { Collection } from './features/collection/collection';
import { Decks } from './features/decks/decks';
import { Portfolio } from './features/portfolio/portfolio';
import { TierList } from './features/tier-list/tier-list';
import { Top } from './features/top/top';
import { Wishlist } from './features/wishlist/wishlist';
import { Openings } from './features/openings/openings';
import { Calendar } from './features/calendar/calendar';
import { Scan } from './features/scan/scan';
import { AdminCatalog } from './features/admin-catalog/admin-catalog';

export const VIEWS = ['tiers', 'collection', 'decks', 'top', 'wishlist', 'openings', 'portfolio', 'calendar', 'scan', 'admin'] as const;
export type View = (typeof VIEWS)[number];

const BRAND = 'One Piece Collection';

/** una route per sezione; la home (/) è la tier list */
export const routes: Routes = [
  { path: '', component: TierList, title: `Tier list | ${BRAND}` },
  { path: 'tier-list', redirectTo: '' },
  { path: 'collection', component: Collection, title: `Collection | ${BRAND}` },
  { path: 'decks', component: Decks, title: `Decks | ${BRAND}` },
  { path: 'top', component: Top, title: `Top decks | ${BRAND}` },
  { path: 'wishlist', component: Wishlist, title: `Wishlist | ${BRAND}` },
  { path: 'openings', component: Openings, title: `Pack openings | ${BRAND}` },
  { path: 'portfolio', component: Portfolio, title: `Portfolio | ${BRAND}` },
  { path: 'calendar', component: Calendar, title: `Calendar | ${BRAND}` },
  { path: 'scan', component: Scan, title: `Scan cards | ${BRAND}` },
  { path: 'admin', component: AdminCatalog, title: `Catalog admin | ${BRAND}` },
  { path: '**', redirectTo: '' },
];

/** sezione attiva a partire dall'indirizzo corrente */
export function viewOf(url: string): View {
  const first = url.split(/[?#]/)[0].split('/')[1] ?? '';
  return (VIEWS as readonly string[]).includes(first) ? (first as View) : 'tiers';
}
