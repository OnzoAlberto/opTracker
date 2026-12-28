import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';

const CODE = /^[A-Za-z0-9]{2,6}-\d{2,4}$/;
const VERSION = /^[A-Za-z0-9]{2,6}-\d{2,4}(_[a-z]+\d+)?$/i;

/** Carta aperta nella modale di dettaglio: lo stato sta nell'indirizzo (?card=OP01-001), così si può condividere e ricaricare. */
@Injectable({ providedIn: 'root' })
export class CardView {
  private readonly router = inject(Router);
  private readonly url = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map(() => this.router.url)), {
    initialValue: this.router.url,
  });

  readonly code = computed(() => {
    const c = this.router.parseUrl(this.url()).queryParams['card'];
    return typeof c === 'string' && CODE.test(c) ? c.toUpperCase() : null;
  });

  /** versione (imageId) da mostrare per prima, per esempio una carta alternativa: ?card=OP01-001&ver=OP01-001_p1 */
  readonly versionId = computed(() => {
    const v = this.router.parseUrl(this.url()).queryParams['ver'];
    return typeof v === 'string' && VERSION.test(v) ? v : null;
  });

  open(code: string, versionId?: string) {
    this.go(code, versionId);
  }

  close() {
    this.go(null);
  }

  private go(code: string | null, versionId?: string) {
    const tree = this.router.parseUrl(this.router.url);
    const q = { ...tree.queryParams };
    if (code) q['card'] = code;
    else delete q['card'];
    if (code && versionId) q['ver'] = versionId;
    else delete q['ver'];
    tree.queryParams = q;
    void this.router.navigateByUrl(tree);
  }
}
