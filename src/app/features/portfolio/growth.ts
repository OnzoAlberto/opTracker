/** crescita percentuale rispetto al prezzo di riferimento del periodo; 0 se manca il riferimento o il prezzo attuale è una stima */
export function growthPct(now: number, then: number | undefined, estimated: boolean): number {
  if (estimated || !then || then <= 0 || now <= 0) return 0;
  return ((now - then) / then) * 100;
}

export const GROWTH_PERIODS = [7, 30, 90] as const;
