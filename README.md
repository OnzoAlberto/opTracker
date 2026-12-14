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
| `Security__OwnerEmail` | email dell'amministratore (import catalogo, prezzi) |
| `Security__AllowedHosts` | host ammessi, default `localhost;127.0.0.1` |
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
    src/app/
      app.*                    shell: intestazione, menu, scelta della vista
      core/                    auth, api, modelli, store, regole di gioco, utilità
      shared/                  componenti riusabili (notifiche)
      features/                collection, decks, top, wishlist, portfolio, missing, login
