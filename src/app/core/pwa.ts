import { Injectable, signal } from '@angular/core';

interface InstallPromptEvent extends Event {
  prompt(): Promise<void>;
}

/** registra il service worker (solo in contesto sicuro: https o localhost); restituisce true se ci prova */
export function registerServiceWorker(
  nav: Pick<Navigator, 'serviceWorker'> | object = navigator,
  secure: boolean = isSecureContext,
): boolean {
  if (!secure || !('serviceWorker' in nav)) return false;
  (nav as Navigator).serviceWorker.register('sw.js').catch(() => {});
  return true;
}

/** installazione dell'app: il browser decide quando proporla, qui si tiene l'invito per mostrarlo dal menu */
@Injectable({ providedIn: 'root' })
export class Pwa {
  private prompt: InstallPromptEvent | null = null;
  readonly canInstall = signal(false);

  constructor() {
    window.addEventListener('beforeinstallprompt', (e) => {
      e.preventDefault();
      this.prompt = e as InstallPromptEvent;
      this.canInstall.set(true);
    });
    window.addEventListener('appinstalled', () => {
      this.prompt = null;
      this.canInstall.set(false);
    });
  }

  async install() {
    const p = this.prompt;
    if (!p) return;
    this.prompt = null;
    this.canInstall.set(false);
    await p.prompt();
  }
}
