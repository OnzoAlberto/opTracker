import { TestBed } from '@angular/core/testing';
import { MultiSelect } from './multi-select';

function setup() {
  const f = TestBed.createComponent(MultiSelect);
  f.componentRef.setInput('label', 'Colore');
  f.componentRef.setInput('empty', 'Colore: tutti');
  f.componentRef.setInput('options', ['Red', 'Green', 'Blue']);
  f.detectChanges();
  return f;
}

describe('MultiSelect', () => {
  it('senza scelte mostra il testo "tutti"', () => {
    expect(setup().componentInstance.summary()).toBe('Colore: tutti');
  });

  it('le scelte si sommano e si tolgono con un secondo clic', () => {
    const c = setup().componentInstance;
    c.toggle('Red');
    c.toggle('Green');
    expect(c.value()).toEqual(['Red', 'Green']);
    expect(c.summary()).toBe('Colore: Red, Green');
    c.toggle('Red');
    expect(c.value()).toEqual(['Green']);
  });

  it('con più di due scelte mostra il numero', () => {
    const c = setup().componentInstance;
    ['Red', 'Green', 'Blue'].forEach((o) => c.toggle(o));
    expect(c.summary()).toBe('Colore: 3');
  });

  it('azzera le scelte', () => {
    const c = setup().componentInstance;
    c.toggle('Red');
    c.clear();
    expect(c.value()).toEqual([]);
  });

  it('il menu mostra una casella per opzione e le spunte seguono la selezione', () => {
    const f = setup();
    f.componentInstance.toggle('Green');
    f.componentInstance.open.set(true);
    f.detectChanges();
    const boxes = [...f.nativeElement.querySelectorAll('input[type=checkbox]')] as HTMLInputElement[];
    expect(boxes.map((b) => b.checked)).toEqual([false, true, false]);
  });
});
