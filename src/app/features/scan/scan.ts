import { Component, ElementRef, OnDestroy, computed, inject, signal, viewChild } from '@angular/core';
import { VersionRef } from '../../core/models';
import { extractCodes, firstKnown, normalizeCode } from '../../core/scan';
import { Store } from '../../core/store';
import { I18n } from '../../core/i18n/i18n';
import { TPipe } from '../../core/i18n/t.pipe';

type CreateWorker = (lang: string, oem: number, opts: object) => Promise<{ setParameters(p: object): Promise<unknown>; recognize(img: HTMLCanvasElement): Promise<{ data: { text: string } }>; terminate(): Promise<unknown> }>;

/** carica uno script del sito solo quando serve (il lettore OCR pesa parecchi MB) */
function loadScript(src: string): Promise<void> {
  return new Promise((resolve, reject) => {
    if (document.querySelector(`script[src="${src}"]`)) return resolve();
    const el = document.createElement('script');
    el.src = src;
    el.onload = () => resolve();
    el.onerror = () => reject(new Error(src));
    document.head.appendChild(el);
  });
}

interface Added {
  imageId: string;
  code: string;
  label: string;
  qty: number;
}

@Component({
  selector: 'app-scan',
  imports: [TPipe],
  templateUrl: './scan.html',
  styleUrl: './scan.css',
})
export class Scan implements OnDestroy {
  private readonly i18n = inject(I18n);
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  private stream: MediaStream | null = null;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private worker: { recognize(img: HTMLCanvasElement): Promise<{ data: { text: string } }>; terminate(): Promise<unknown> } | null = null;

  readonly cameraOn = signal(false);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly manual = signal('');
  readonly code = signal('');
  readonly picked = signal('');
  readonly qty = signal(1);
  readonly added = signal<Added[]>([]);

  constructor(readonly store: Store) {}

  private readonly byCode = computed(() => {
    const m = new Map<string, VersionRef[]>();
    for (const v of this.store.versionIndex().values()) (m.get(v.code) ?? m.set(v.code, []).get(v.code)!).push(v);
    for (const l of m.values()) l.sort((a, b) => Number(b.label === 'Base') - Number(a.label === 'Base') || a.imageId.localeCompare(b.imageId, 'en', { numeric: true }));
    return m;
  });

  readonly versions = computed(() => this.byCode().get(this.code()) ?? []);
  readonly current = computed(() => this.versions().find((v) => v.imageId === this.picked()) ?? this.versions()[0]);

  async startCamera() {
    this.error.set('');
    if (!navigator.mediaDevices?.getUserMedia) {
      this.error.set(this.i18n.t('Questo browser non permette di usare la fotocamera.'));
      return;
    }
    try {
      this.stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' }, width: { ideal: 1920 } }, audio: false });
      this.cameraOn.set(true);
      setTimeout(() => {
        const v = this.video()?.nativeElement;
        if (v && this.stream) {
          v.srcObject = this.stream;
          void v.play();
        }
        this.loop();
      });
    } catch {
      this.error.set(this.i18n.t('Fotocamera non disponibile: controlla il permesso del browser.'));
    }
  }

  /** lettura automatica: prova ogni poco finché non trova un codice; si ferma mentre si conferma una carta */
  private loop() {
    if (!this.cameraOn()) return;
    if (!this.busy() && !this.code()) void this.capture(true);
    this.timer = setTimeout(() => this.loop(), 700);
  }

  stopCamera() {
    clearTimeout(this.timer);
    this.stream?.getTracks().forEach((t) => t.stop());
    this.stream = null;
    this.cameraOn.set(false);
  }

  private async ocr(): Promise<{ recognize(img: HTMLCanvasElement): Promise<{ data: { text: string } }>; terminate(): Promise<unknown> }> {
    if (this.worker) return this.worker;
    await loadScript('/ocr/tesseract.min.js');
    const w = await (window as unknown as { Tesseract: { createWorker: CreateWorker } }).Tesseract.createWorker('eng', 1, {
      workerPath: '/ocr/worker.min.js',
      corePath: '/ocr/core',
      langPath: '/ocr/lang',
      workerBlobURL: false,
    });
    await w.setParameters({ tessedit_char_whitelist: 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-' });
    this.worker = w as unknown as typeof this.worker;
    return this.worker!;
  }

  /** scatta un fotogramma e legge il codice stampato in basso a destra della carta */
  async capture(auto = false) {
    const v = this.video()?.nativeElement;
    if (!v || !v.videoWidth || this.busy()) return;
    this.busy.set(true);
    if (!auto) this.error.set('');
    try {
      const w = v.videoWidth;
      const h = v.videoHeight;
      // la carta va inquadrata a tutta altezza: il codice sta nella metà destra, nel quarto inferiore
      const sx = w * 0.3;
      const sy = h * 0.55;
      const sw = w * 0.7;
      const sh = h * 0.45;
      const scale = Math.min(2, 1400 / sw);
      const c = document.createElement('canvas');
      c.width = Math.round(sw * scale);
      c.height = Math.round(sh * scale);
      const ctx = c.getContext('2d', { willReadFrequently: true })!;
      ctx.filter = 'grayscale(1) contrast(1.6)';
      ctx.drawImage(v, sx, sy, sw, sh, 0, 0, c.width, c.height);
      const worker = await this.ocr();
      const { data } = await worker.recognize(c);
      const known = new Set(this.byCode().keys());
      const found = firstKnown(extractCodes(data.text), known);
      if (found) this.choose(found);
      else if (!auto) this.error.set(this.i18n.t('Codice non riconosciuto: riprova avvicinando la carta o scrivilo a mano.'));
    } catch {
      if (!auto) this.error.set(this.i18n.t('Lettura non riuscita: scrivi il codice a mano.'));
    } finally {
      this.busy.set(false);
    }
  }

  lookup() {
    const code = normalizeCode(this.manual());
    if (this.byCode().has(code)) {
      this.error.set('');
      this.choose(code);
    } else this.error.set(this.i18n.t('Codice non trovato nel catalogo.'));
  }

  private choose(code: string) {
    this.code.set(code);
    this.picked.set('');
    this.qty.set(1);
  }

  setQty(n: number) {
    this.qty.set(Math.max(1, Math.min(99, n)));
  }

  confirm() {
    const v = this.current();
    if (!v) return;
    this.store.setQty(v.imageId, this.store.qty(v.imageId) + this.qty());
    const list = this.added();
    const i = list.findIndex((a) => a.imageId === v.imageId);
    this.added.set(i >= 0 ? list.map((a, j) => (j === i ? { ...a, qty: a.qty + this.qty() } : a)) : [{ imageId: v.imageId, code: v.code, label: v.label, qty: this.qty() }, ...list]);
    this.code.set('');
    this.manual.set('');
  }

  cancel() {
    this.code.set('');
  }

  total = computed(() => this.added().reduce((a, x) => a + x.qty, 0));

  ngOnDestroy() {
    this.stopCamera();
    void this.worker?.terminate();
  }
}
