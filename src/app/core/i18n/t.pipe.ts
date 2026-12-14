import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18n } from './i18n';

/** {{ 'Testo italiano' | t }}  oppure  {{ 'Ciao {nome}' | t: { nome: x } }} */
@Pipe({ name: 't', pure: false })
export class TPipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(key: string, params?: Record<string, string | number | undefined | null>): string {
    return this.i18n.t(key, params);
  }
}
