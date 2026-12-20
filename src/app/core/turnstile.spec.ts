import { describe, expect, it } from 'vitest';
import { captchaBody } from './turnstile';

describe('CAPTCHA', () => {
  it('aggiunge il token nel formato di Supabase solo se c\'è', () => {
    expect(captchaBody('abc')).toEqual({ gotrue_meta_security: { captcha_token: 'abc' } });
    expect(captchaBody(null)).toEqual({});
    expect(captchaBody(undefined)).toEqual({});
  });
});
