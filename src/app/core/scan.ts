/** Lettura dei codici carta dal testo riconosciuto (OCR) o scritto a mano. */

const PREFIXES = ['OP', 'EB', 'ST', 'PRB', 'P'];

/** l'OCR confonde spesso O/o con 0 e I/l/| con 1 nelle cifre */
const fixDigits = (s: string) => s.replace(/[Oo]/g, '0').replace(/[Il|]/g, '1');

/** codici carta (es. OP01-001, ST10-003, P-045) trovati nel testo, in ordine e senza doppioni */
export function extractCodes(text: string): string[] {
  const out: string[] = [];
  const re = /\b(OP|EB|ST|PRB|P)\s*([0-9OoIl|]{0,2})\s*[-–—_.]\s*([0-9OoIl|]{3})\b/gi;
  for (const m of text.matchAll(re)) {
    const prefix = m[1].toUpperCase();
    const mid = fixDigits(m[2]);
    if (!PREFIXES.includes(prefix)) continue;
    if (prefix === 'P' ? mid !== '' : mid.length !== 2) continue;
    const code = `${prefix}${mid}-${fixDigits(m[3])}`;
    if (!out.includes(code)) out.push(code);
  }
  return out;
}

/** il primo codice riconosciuto che esiste nel catalogo */
export const firstKnown = (codes: readonly string[], known: ReadonlySet<string>): string | null => codes.find((c) => known.has(c)) ?? null;

/** da scritto a mano ("op1 5", "OP01001"...) al formato del catalogo */
export function normalizeCode(input: string): string {
  const s = input.toUpperCase().replace(/[^A-Z0-9]/g, '');
  const m = s.match(/^(OP|EB|ST|PRB)(\d{2})(\d{3})$/) ?? s.match(/^(P)()(\d{3})$/);
  return m ? `${m[1]}${m[2]}-${m[3]}` : input.trim().toUpperCase();
}
