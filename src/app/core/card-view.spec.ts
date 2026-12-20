import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { CardView } from './card-view';

describe('CardView', () => {
  function setup() {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: '**', children: [] }])] });
    return { view: TestBed.inject(CardView), router: TestBed.inject(Router) };
  }

  it('apre e chiude una carta tenendo percorso e altri parametri', async () => {
    const { view, router } = setup();
    await router.navigateByUrl('/top?set=OP13');

    view.open('op01-001');
    await new Promise((r) => setTimeout(r, 0));
    expect(router.url).toBe('/top?set=OP13&card=op01-001');
    expect(view.code()).toBe('OP01-001');

    view.close();
    await new Promise((r) => setTimeout(r, 0));
    expect(router.url).toBe('/top?set=OP13');
    expect(view.code()).toBeNull();
  });

  it('ignora codici non validi', async () => {
    const { view, router } = setup();
    await router.navigateByUrl('/?card=../etc');
    expect(view.code()).toBeNull();
  });
});
