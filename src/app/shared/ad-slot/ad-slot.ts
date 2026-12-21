import { Component, ElementRef, effect, inject, viewChild } from '@angular/core';
import { Ads, loadAdSense } from '../../core/ads';
import { TPipe } from '../../core/i18n/t.pipe';
import { SITE } from '../../core/site';

declare global {
  interface Window {
    adsbygoogle?: unknown[];
  }
}

/** Riquadro pubblicitario Google AdSense prima del piè di pagina: compare solo se configurato e dopo il consenso. */
@Component({
  selector: 'app-ad-slot',
  imports: [TPipe],
  templateUrl: './ad-slot.html',
  styleUrl: './ad-slot.css',
})
export class AdSlot {
  readonly ads = inject(Ads);
  private readonly host = viewChild<ElementRef<HTMLElement>>('host');
  private shown = false;

  constructor() {
    effect(() => {
      const el = this.host()?.nativeElement;
      if (!el || this.ads.consent() !== 'yes' || this.shown) return;
      this.shown = true;
      loadAdSense();
      const ins = document.createElement('ins');
      ins.className = 'adsbygoogle';
      ins.style.display = 'block';
      ins.setAttribute('data-ad-client', SITE.adsenseClient);
      ins.setAttribute('data-ad-slot', SITE.adsenseSlot);
      ins.setAttribute('data-ad-format', 'auto');
      ins.setAttribute('data-full-width-responsive', 'true');
      el.appendChild(ins);
      try {
        (window.adsbygoogle = window.adsbygoogle || []).push({});
      } catch { /* annuncio non caricato: nessun effetto sul sito */ }
    });
  }
}
