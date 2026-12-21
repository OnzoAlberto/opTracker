import { Component, inject, signal } from '@angular/core';
import { Ads } from '../../core/ads';
import { SITE } from '../../core/site';
import { TPipe } from '../../core/i18n/t.pipe';
import { BugReport } from '../bug-report/bug-report';
import { Legal } from '../legal/legal';
import { LegalKey } from '../legal/legal.content';

/** Piè di pagina: diritti, disclaimer, link legali e invito a Ko-fi. */
@Component({
  selector: 'app-footer',
  imports: [Legal, BugReport, TPipe],
  templateUrl: './footer.html',
  styleUrl: './footer.css',
})
export class Footer {
  readonly site = SITE;
  readonly ads = inject(Ads);
  readonly year = new Date().getFullYear();
  readonly open = signal<LegalKey | null>(null);
  readonly bug = signal(false);
}
