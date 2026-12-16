import { TestBed } from '@angular/core/testing';
import { Pwa, registerServiceWorker } from './pwa';

describe('registerServiceWorker', () => {
  it('registra sw.js in contesto sicuro', () => {
    const register = vi.fn().mockResolvedValue({});
    expect(registerServiceWorker({ serviceWorker: { register } } as never, true)).toBe(true);
    expect(register).toHaveBeenCalledWith('sw.js');
  });

  it('non fa nulla senza supporto o senza https', () => {
    const register = vi.fn().mockResolvedValue({});
    expect(registerServiceWorker({}, true)).toBe(false);
    expect(registerServiceWorker({ serviceWorker: { register } } as never, false)).toBe(false);
    expect(register).not.toHaveBeenCalled();
  });

  it('un errore di registrazione non rompe l\'app', () => {
    const register = vi.fn().mockRejectedValue(new Error('no'));
    expect(registerServiceWorker({ serviceWorker: { register } } as never, true)).toBe(true);
  });
});

describe('Pwa', () => {
  it('mostra l\'installazione solo quando il browser la propone, e la usa una volta', async () => {
    const pwa = TestBed.inject(Pwa);
    expect(pwa.canInstall()).toBe(false);

    const prompt = vi.fn().mockResolvedValue(undefined);
    const ev = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), { prompt });
    window.dispatchEvent(ev);
    expect(ev.defaultPrevented).toBe(true);
    expect(pwa.canInstall()).toBe(true);

    await pwa.install();
    expect(prompt).toHaveBeenCalledTimes(1);
    expect(pwa.canInstall()).toBe(false);

    await pwa.install();
    expect(prompt).toHaveBeenCalledTimes(1);
  });

  it('dopo l\'installazione l\'invito sparisce', () => {
    const pwa = TestBed.inject(Pwa);
    window.dispatchEvent(Object.assign(new Event('beforeinstallprompt', { cancelable: true }), { prompt: vi.fn() }));
    expect(pwa.canInstall()).toBe(true);
    window.dispatchEvent(new Event('appinstalled'));
    expect(pwa.canInstall()).toBe(false);
  });
});
