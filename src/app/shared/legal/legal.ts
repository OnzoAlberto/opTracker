import { Component, HostListener, computed, input, output } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';
import { LEGAL, LegalDoc, LegalKey } from './legal.content';

/** Finestra con informativa privacy, cookie e condizioni d'uso. */
@Component({
  selector: 'app-legal',
  imports: [TPipe],
  templateUrl: './legal.html',
  styleUrl: './legal.css',
})
export class Legal {
  readonly doc = input.required<LegalKey>();
  readonly closed = output<void>();
  readonly switched = output<LegalKey>();

  readonly tabs: { key: LegalKey; label: string }[] = [
    { key: 'privacy', label: 'Privacy' },
    { key: 'cookies', label: 'Cookie' },
    { key: 'terms', label: "Condizioni d'uso" },
  ];

  readonly content = computed<LegalDoc>(() => LEGAL[this.i18n.lang() === 'it' ? 'it' : 'en'][this.doc()]);

  constructor(private readonly i18n: I18n) {}

  @HostListener('document:keydown.escape')
  close() {
    this.closed.emit();
  }
}
