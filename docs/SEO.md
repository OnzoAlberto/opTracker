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

## Pagine pubbliche

- **Modalità ospite**: senza account si sfogliano catalogo e top deck in sola lettura (`/api/catalog`, `/api/meta`, `/api/top/*` in GET, senza `refresh`). I prezzi non sono pubblici: `/api/prices` richiede l'accesso, il catalogo per gli ospiti arriva senza `market_price` e le pagine dei set non li mostrano. Le sezioni personali (mazzi, wishlist, portafoglio) e ogni modifica rimandano all'accesso. Le regole stanno in `ApiAuthMiddleware`.
- **Pagine dei set per Google**: `/sets` (elenco) e `/sets/op01`, `/sets/st01`… sono HTML generato dal backend (`SetPages`, `PagesController`) con titolo, descrizione, indirizzo canonico e tabella delle carte (codice, nome, rarità, tipo, colore): Google le legge senza eseguire JavaScript. Ogni pagina rimanda all'app con `/?set=OP01`.
- **Route**: una per sezione (`/` tier list, `/collection`, `/decks`, `/top`, `/wishlist`, `/portfolio`), definite in `src/app/app.routes.ts`; il backend riporta ogni indirizzo sconosciuto a `index.html` (`MapFrontendFallback`). Cloudflare Web Analytics conta così le visite per sezione.
- **Sitemap**: `sitemap.xml` è un indice che rimanda a `sitemap-main.xml` (home, statica) e a `/sitemap-sets.xml` (generata dal catalogo). In Search Console basta aver inviato `sitemap.xml`; se la sitemap risulta "Impossibile recuperare", reinviala.
- I set sono raggruppati per prefisso del codice (OP01, ST01, EB01, PRB01, P…) e contano solo le carte base, non le alt art.

## Prossimi passi (in ordine di resa)

1. **Pagine di altro tipo**: singole carte (`/cards/op01-001`), banlist, regole del formato. Stesso metodo dei set.
2. **Immagini**: immagine di anteprima social 1200×630 (ora è il logo, piccolo) e, nelle pagine dei set, le immagini delle carte con `alt`.
3. **Link in ingresso**: presenta il progetto nelle community di One Piece TCG (Reddit r/OPTCG, Discord, gruppi Facebook) e nel repository GitHub (descrizione e topic: `one-piece-tcg`, `optcg`, `collection-tracker`).
4. **Aggiornamenti regolari**: prezzi e catalogo aggiornati tengono vive le pagine.
5. **Dominio proprio** quando vorrai spingere davvero la SEO.

## Cosa non serve

Tag `keywords`, ripetizione di parole chiave, pagine per ogni lingua con testo tradotto automaticamente senza revisione.

## Statistiche di traffico

Cloudflare Web Analytics (gratuito, senza cookie, non serve spostare il dominio): crea un sito su dash.cloudflare.com → *Analytics & Logs → Web Analytics*, copia il token e mettilo in `analyticsToken` di `src/app/core/site.ts`. Lo script parte solo sull'indirizzo pubblico (`SITE.url`), non in locale. La CSP consente solo `static.cloudflareinsights.com` e `cloudflareinsights.com`. Se aggiungi altri strumenti (Google Analytics, pubblicità) vanno aggiornati CSP e testi cookie/privacy, e serve un banner di consenso.

## App installabile (PWA)

- `public/manifest.webmanifest` + `public/icons/` (generate dal logo) rendono il sito installabile; `public/sw.js` è un service worker scritto a mano, senza dipendenze.
- Mette in cache solo file del sito: js/css con hash (immutabili), logo e icone (aggiornati in background) e l'ultima `index.html` come ripiego senza rete. `/api`, `/sets` e i siti esterni (immagini delle carte, Supabase) non passano dal service worker.
- Per cambiare strategia basta aggiornare `CACHE` in `sw.js` (la vecchia cache viene cancellata). Il browser ricontrolla `sw.js` a ogni visita, quindi un deploy si propaga da solo.
- Il pulsante "Installa app" nel menu compare solo quando il browser propone l'installazione (`core/pwa.ts`).

## Tier list (home)

- La home (`/`) è la tier list dei leader, calcolata nel browser da `/api/top/meta` (dati Egman, pubblici anche per gli ospiti): `src/app/core/tiers.ts`.
- Punteggio 0–100 = 60 punti dalla conversione al top cut rispetto alla media (correzione bayesiana) + 40 dalla quota di giocatori (massimo al 12%). Soglie: S ≥ 75, A ≥ 58, B ≥ 40, il resto C; sotto 20 giocatori il leader resta senza tier. I valori sono costanti in `tiers.ts`.
- Tier **spicy** (🌶, dopo la C): per chi sarebbe in C o senza tier ma ha quota < 3%, almeno 10 giocatori, almeno 2 top cut e una conversione al top cut sopra la media del campo. Costante `SPICY` in `tiers.ts`.
- Cliccando un leader si apre `/top?set=…&size=…&leader=…`.

## Liste da onepiecetopdecks.com

- Oltre a Egman, le liste dei mazzi (scheda Top) includono quelle di onepiecetopdecks.com: solo formato inglese, espansione attuale e precedente, solo tornei grandi (FS, TC, regional…), solo liste con autore e piazzamento e 51 carte.
- Niente doppioni con Egman: una lista è scartata se ha le stesse carte di una già presente o lo stesso giocatore nello stesso giorno.
- Se il sito cambia struttura o non risponde, la fonte restituisce una lista vuota e restano i dati Egman. Cache su disco 12 ore (`data/stats/topdecks-<set>.json`).
