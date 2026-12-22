import { authHook } from './auth';

/** Client HTTP verso il backend: aggiunge il token e gestisce errori e 401. */
const API = '/api/';

export async function call<T>(path: string, init?: RequestInit): Promise<T> {
  const token = await authHook.token();
  const headers = new Headers(init?.headers);
  if (token) headers.set('Authorization', 'Bearer ' + token);
  const res = await fetch(API + path, { ...init, headers });
  if (res.status === 401) authHook.unauthorized();
  if (!res.ok) {
    let detail = '';
    try {
      detail = ((await res.json()) as { detail?: string }).detail ?? '';
    } catch {
      /* corpo non JSON */
    }
    throw new Error(detail || `HTTP ${res.status}`);
  }
  return res.status === 204 ? (undefined as T) : ((await res.json()) as T);
}

export const json = (method: string, body: unknown): RequestInit => ({
  method,
  headers: { 'content-type': 'application/json' },
  body: JSON.stringify(body),
});

/** come call, ma restituisce il file (per esempio un'immagine) invece di un JSON */
export async function callBlob(path: string): Promise<Blob> {
  const token = await authHook.token();
  const headers = new Headers();
  if (token) headers.set('Authorization', 'Bearer ' + token);
  const res = await fetch(API + path, { headers });
  if (res.status === 401) authHook.unauthorized();
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.blob();
}
