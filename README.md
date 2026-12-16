# One Piece Collection (opTracker)

Tracker della collezione One Piece TCG: catalogo, collezione, mazzi, top deck, wishlist e portafoglio.
Frontend Angular + backend .NET 8, dati su PostgreSQL (Supabase) con ripiego su file JSON, login con Supabase Auth.

## Avvio

    cd api && dotnet run          # backend su http://localhost:5080
    npm install && npm start      # frontend su http://localhost:4200

Su Windows basta `Avvia.bat`.

## Configurazione (variabili d'ambiente, mai nel repository)

| Variabile | Uso |
|---|---|
| `Db__ConnectionString` | connessione PostgreSQL (se manca: file JSON in `api/data`) |
| `Supabase__Url`, `Supabase__AnonKey` | attiva il login (se mancano: modalità locale a utente singolo) |
| `Supabase__ServiceRoleKey` | facoltativa, solo come variabile d'ambiente (mai nel repo): permette a "Elimina account" di rimuovere anche l'utente da Supabase Auth |
| `Security__OwnerEmail` | email dell'amministratore (import catalogo, prezzi) |
| `Security__AllowedHosts` | host ammessi, default `localhost;127.0.0.1` |
| `Security__BehindProxy` | `true` dietro un proxy (Render): usa l'IP reale e riconosce https; il Dockerfile lo imposta |
| `PORT` | porta di ascolto (la imposta l'hosting; in locale resta 5080) |
| `CardTrader__Token` | token API CardTrader |

Esempio in `api/appsettings.example.json`. `api/appsettings.json`, `api/data/` e `collezione*` sono esclusi da git.

## Struttura

    api/
      Program.cs               composizione dell'app
      Controllers/             endpoint HTTP (uno per risorsa, rotte sotto /api)
      Services/                logica: Auth, CardTrader, import catalogo, top deck
      Persistence/             Db, dati per utente, BlobStore (PostgreSQL / file)
      Models/                  record scambiati con il frontend
      Validation/              controlli sugli input
      Middleware/              autenticazione, intestazioni di sicurezza
      Extensions/              registrazione servizi e pipeline
    api.Tests/                 test xUnit, stesse cartelle di api/ (Validation, Persistence, Services, Controllers, Middleware, Models, Support)
    src/app/
      app.*                    shell: intestazione, menu, scelta della vista
      core/                    auth, api, modelli, store, regole di gioco, utilità, site.ts (dati del sito)
      shared/                  componenti riusabili: notifiche, footer (diritti, Ko-fi), finestre legali (privacy, cookie, condizioni)
      features/                landing, login, collection, decks, top, wishlist, portfolio, missing
    docs/                      documentazione (SEO.md)

## Test

    dotnet test api.Tests         # backend (xUnit): validazione, persistenza su file, auth, controller, middleware
    npm test                      # frontend (Vitest): store, regole, utilità catalogo, traduzioni

I test del backend usano cartelle temporanee e chiamate HTTP simulate (Supabase): niente rete, niente database.
I test del frontend stanno accanto al codice (`*.spec.ts`); lo spec delle traduzioni controlla che tutte le lingue abbiano le stesse chiavi e gli stessi segnaposto.

## Pubblicazione (Render, un solo servizio)

Il `Dockerfile` compila Angular e .NET in un'unica immagine: il backend serve anche il frontend (`wwwroot`), quindi un solo indirizzo e niente CORS.

1. Render → New → Blueprint → scegli questo repository (legge `render.yaml`).
2. Inserisci le variabili d'ambiente della tabella sopra dal pannello di Render (mai nel repository). `Security__AllowedHosts` è l'host pubblico, es. `optracker.onrender.com`.
3. Supabase → Authentication → URL Configuration: imposta Site URL e Redirect URLs sull'indirizzo pubblico (e aggiungilo agli origins autorizzati di Google).

Prova locale: `docker build -t optracker .` e `docker run -p 8080:8080 -e PORT=8080 -e Security__AllowedHosts=localhost optracker`.

## Dati del sito da personalizzare

In `src/app/core/site.ts`: nome del titolare, email di contatto per la privacy, link Ko-fi e indirizzo pubblico. I testi legali (`src/app/shared/legal/legal.content.ts`) sono un modello generico: rileggili e adattali. La strategia SEO è in `docs/SEO.md`.

## Modalità ospite e pagine pubbliche

Senza account si sfogliano catalogo (senza prezzi) e top deck in sola lettura; ogni sezione ha la sua route (`/`, `/decks`, `/top`, `/wishlist`, `/portfolio`); mazzi, wishlist, portafoglio e ogni modifica chiedono l'accesso. Il backend pubblica anche `/sets` e `/sets/<codice>` (HTML per i motori di ricerca) e `/sitemap-sets.xml`. Dettagli in `docs/SEO.md`.

L'app è installabile (PWA): manifest e icone in `public/`, service worker in `public/sw.js`. Dettagli in `docs/SEO.md`.
