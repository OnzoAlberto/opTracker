import { Component, inject } from '@angular/core';
import { Store } from '../core/store';

/** Notifiche in alto a destra (stili globali in src/styles.css). */
@Component({
  selector: 'app-toasts',
  template: `
    <div class="toasts" aria-live="polite">
      @for (t of store.toasts(); track t.id) {
        <div class="toast" [class]="'toast ' + t.kind" role="status" (click)="store.dismiss(t.id)">
          <span class="ico">{{ t.kind === 'err' ? '!' : t.kind === 'info' ? 'i' : '✓' }}</span>
          <span class="txt">{{ t.text }}</span>
        </div>
      }
    </div>
  `,
})
export class Toasts {
  readonly store = inject(Store);
}
