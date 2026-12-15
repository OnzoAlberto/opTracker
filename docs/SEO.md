# Strategia SEO

Obiettivo: far trovare One Piece Collection a chi cerca un tracker di collezione, un deck builder o la banlist del gioco di carte One Piece.

## Già fatto (nel codice)

- Pagina iniziale pubblica con un solo `h1`, testo descrittivo e le quattro funzioni principali.
- `index.html`: titolo, descrizione, indirizzo canonico, anteprime social (Open Graph e Twitter), dati strutturati `WebApplication`, e un testo di base dentro `<app-root>` leggibile anche senza JavaScript (Angular lo sostituisce all'avvio).
- `public/robots.txt` (blocca solo `/api/`) e `public/sitemap.xml`.
- Cache lunga per i file con hash, `index.html` sempre riletto; HTTPS con HSTS.
- Lingua del documento aggiornata con la lingua scelta.

## Da fare a mano, una volta

1. **Google Search Console** (gratuito): aggiungi il sito come "Prefisso URL" `https://onepiece-collection.onrender.com/`, verifica la proprietà con il tag meta HTML (da inserire in `src/index.html`), poi *Sitemap → invia* `sitemap.xml` e *Controllo URL → Richiedi indicizzazione* per la home.
2. **Bing Webmaster Tools**: puoi importare il sito direttamente da Search Console.
3. **Quando avrai un dominio tuo**: aggiorna `SITE.url` in `src/app/core/site.ts`, il canonical, `og:url` e il JSON-LD in `src/index.html`, `public/sitemap.xml` e la riga `Sitemap` di `public/robots.txt`; poi in Search Console usa "Cambio di indirizzo" se avevi già indicizzato il vecchio.

## Parole chiave su cui puntare

One Piece TCG collection tracker · One Piece card game deck builder · OPTCG banlist · prezzi carte One Piece (CardTrader) · One Piece TCG top deck · One Piece card game proxy.
Usale in modo naturale nei titoli e nei testi delle pagine pubbliche, senza ripeterle a forza.

## Limite attuale

Tutto ciò che sta dietro il login non è indicizzabile, ed è corretto: sono dati personali. Oggi Google vede una sola pagina pubblica. Per posizionarsi su più ricerche servono più pagine pubbliche con contenuto utile.

## Prossimi passi (in ordine di resa)

1. **Pagine pubbliche con indirizzo proprio** (per esempio `/banlist`, `/set/op01`): lista carte di ogni set, banlist aggiornata, regole del formato. Richiedono routing e prerendering di Angular (`@angular/ssr` o prerender statico), così Google riceve HTML già pronto.
2. **Immagini**: `alt` descrittivi e immagine di anteprima social 1200×630 (ora è il logo, piccolo).
3. **Prestazioni**: controlla Lighthouse (Core Web Vitals); il bundle iniziale è già sotto 500 kB.
4. **Link in ingresso**: presenta il progetto nelle community di One Piece TCG (Reddit r/OPTCG, Discord italiani e internazionali, gruppi Facebook) e nel repository GitHub (descrizione e topic: `one-piece-tcg`, `optcg`, `collection-tracker`).
5. **Aggiornamenti regolari**: banlist e regole cambiano spesso: una pagina tenuta aggiornata attira ricerche ricorrenti.

## Cosa non serve

Tag `keywords`, ripetizione di parole chiave, pagine per ogni lingua con testo tradotto automaticamente senza revisione.

## Statistiche di traffico

Cloudflare Web Analytics (gratuito, senza cookie, non serve spostare il dominio): crea un sito su dash.cloudflare.com → *Analytics & Logs → Web Analytics*, copia il token e mettilo in `analyticsToken` di `src/app/core/site.ts`. Lo script parte solo sull'indirizzo pubblico (`SITE.url`), non in locale. La CSP consente solo `static.cloudflareinsights.com` e `cloudflareinsights.com`. Se aggiungi altri strumenti (Google Analytics, pubblicità) vanno aggiornati CSP e testi cookie/privacy, e serve un banner di consenso.
