import { SITE } from '../../core/site';

export type LegalKey = 'privacy' | 'cookies' | 'terms';
export interface LegalDoc {
  title: string;
  sections: { h?: string; p: string[] }[];
}

const owner = SITE.owner;
const mail = SITE.contactEmail;

/** Testi legali (modello generico, non è una consulenza legale). Le lingue senza testo proprio usano l'inglese. */
export const LEGAL: Record<'it' | 'en', Record<LegalKey, LegalDoc>> = {
  it: {
    privacy: {
      title: 'Informativa sulla privacy',
      sections: [
        { h: 'Titolare del trattamento', p: [`${owner}, contattabile all'indirizzo ${mail}.`] },
        {
          h: 'Quali dati trattiamo',
          p: [
            `Indirizzo email e password (gestite da Supabase: la password è conservata cifrata e non è visibile al titolare). Se scegli "Continua con Google" riceviamo da Google il tuo indirizzo email.`,
            `I dati che inserisci nell'app: carte possedute, wishlist, prezzi di acquisto, mazzi e il valore giornaliero della collezione.`,
            `Le segnalazioni che invii dal modulo "Segnala un problema": testo, pagina, lingua, browser e l'eventuale email che scegli di scrivere.`,
            `Dati tecnici di connessione (per esempio l'indirizzo IP) registrati dal fornitore di hosting per sicurezza e funzionamento.`,
          ],
        },
        {
          h: 'Perché e con quale base giuridica',
          p: [
            `Per fornirti il servizio (creare l'account, salvare e mostrare la tua collezione): esecuzione del servizio richiesto, art. 6.1.b GDPR.`,
            `Per la sicurezza e la prevenzione di abusi (limiti di richieste, log tecnici): legittimo interesse, art. 6.1.f GDPR.`,
          ],
        },
        {
          h: 'Con chi li condividiamo',
          p: [
            `Con i fornitori che fanno funzionare il sito, in qualità di responsabili del trattamento: Supabase (accesso e database), Render (hosting), Cloudflare (statistiche aggregate di visita, senza cookie) e, solo se scegli l'accesso con Google, Google. I dati dell'account non vengono venduti. Se accetti gli annunci, Google AdSense tratta alcuni dati di navigazione come titolare autonomo (vedi la pagina Cookie).`,
            `I fornitori possono trattare i dati anche fuori dallo Spazio economico europeo, con le garanzie che adottano (per esempio le clausole contrattuali standard).`,
          ],
        },
        { h: 'Per quanto tempo', p: [`Finché mantieni l'account. Puoi eliminarlo, con tutti i tuoi dati, in qualsiasi momento dal menu ⚙ → «Elimina account», oppure chiederlo scrivendo a ${mail}.`] },
        {
          h: 'I tuoi diritti',
          p: [
            `Puoi chiedere accesso, rettifica, cancellazione, limitazione, portabilità dei dati e opporti al trattamento. Puoi esportare la tua collezione dal menu dell'app. Per esercitare i diritti scrivi a ${mail}.`,
            `Hai inoltre il diritto di presentare reclamo al Garante per la protezione dei dati personali (garanteprivacy.it).`,
          ],
        },
      ],
    },
    cookies: {
      title: 'Cookie e archiviazione locale',
      sections: [
        {
          p: [
            `Questo sito non usa cookie di profilazione propri. Per conoscere in forma aggregata quante persone lo visitano usa Cloudflare Web Analytics, che non usa cookie, non registra dati personali identificabili e non ti segue tra siti diversi.`,
            `Usa solo l'archiviazione locale del browser (localStorage), necessaria al funzionamento: la sessione di accesso, la lingua scelta e le tue preferenze (per esempio quante copie tenere per gli scambi). Non servono a tracciarti e non richiedono consenso.`,
            `Pubblicità: il sito può mostrare annunci di Google AdSense. Google può usare cookie e identificativi per mostrare e misurare gli annunci, anche personalizzati. Nulla di questo viene caricato finché non premi «Accetta» nel riquadro in fondo alla pagina; se rifiuti non vedrai annunci. Puoi cambiare scelta in ogni momento da «Preferenze annunci» nel piè di pagina. Informazioni su come Google usa i dati: policies.google.com/technologies/ads.`,
            `Puoi cancellare questi dati dalle impostazioni del browser: dovrai accedere di nuovo.`,
          ],
        },
      ],
    },
    terms: {
      title: "Condizioni d'uso",
      sections: [
        {
          p: [
            `${SITE.name} è un progetto personale, gratuito e non ufficiale. Non è affiliato, approvato né sponsorizzato da Bandai né da Toei Animation. One Piece, One Piece Card Game e i relativi nomi, immagini e marchi appartengono ai rispettivi proprietari e sono citati solo per identificare le carte.`,
            `I prezzi e i dati dei tornei provengono da servizi di terzi (per esempio CardTrader, optcgapi, Egman Events) e sono indicativi: non garantiamo che siano corretti, completi o aggiornati. Regole e banlist vanno verificate sul sito ufficiale.`,
            `Alcuni link verso CardTrader sono link di affiliazione: se acquisti dopo averli usati, il titolare del sito può ricevere una commissione, senza alcun costo aggiuntivo per te.`,
            `Il servizio è fornito "così com'è", senza garanzie di disponibilità continua; può cambiare o essere interrotto. Sei responsabile dei dati che inserisci e di conservare le credenziali del tuo account. Ti consigliamo di esportare ogni tanto la tua collezione.`,
            `Possiamo sospendere gli account che abusano del servizio. Si applica la legge italiana. Per qualsiasi richiesta: ${mail}.`,
          ],
        },
      ],
    },
  },
  en: {
    privacy: {
      title: 'Privacy policy',
      sections: [
        { h: 'Data controller', p: [`${owner}, reachable at ${mail}.`] },
        {
          h: 'What data we process',
          p: [
            `Email address and password (handled by Supabase: the password is stored encrypted and is not visible to the controller). If you choose "Continue with Google", we receive your email address from Google.`,
            `The data you enter in the app: cards you own, wishlist, purchase prices, decks and the daily value of your collection.`,
            `Reports you send with the "Report a problem" form: text, page, language, browser and the email address you choose to write, if any.`,
            `Technical connection data (such as the IP address) logged by the hosting provider for security and operation.`,
          ],
        },
        {
          h: 'Why, and on what legal basis',
          p: [
            `To provide the service (create your account, save and show your collection): performance of the requested service, Art. 6(1)(b) GDPR.`,
            `For security and abuse prevention (rate limits, technical logs): legitimate interest, Art. 6(1)(f) GDPR.`,
          ],
        },
        {
          h: 'Who we share it with',
          p: [
            `With the providers that run the site, acting as processors: Supabase (sign-in and database), Render (hosting), Cloudflare (aggregate visit statistics, no cookies) and, only if you choose Google sign-in, Google. Account data is not sold. If you accept ads, Google AdSense processes some browsing data as an independent controller (see the Cookies page).`,
            `Providers may process data outside the European Economic Area, under the safeguards they adopt (for example standard contractual clauses).`,
          ],
        },
        { h: 'How long we keep it', p: [`As long as you keep your account. You can delete it, with all your data, at any time from the ⚙ menu → “Delete account”, or ask for it by writing to ${mail}.`] },
        {
          h: 'Your rights',
          p: [
            `You can ask for access, rectification, erasure, restriction and portability of your data, and object to processing. You can export your collection from the app menu. To exercise your rights write to ${mail}.`,
            `You also have the right to lodge a complaint with your data protection authority.`,
          ],
        },
      ],
    },
    cookies: {
      title: 'Cookies and local storage',
      sections: [
        {
          p: [
            `This site does not use its own profiling cookies. To learn in aggregate how many people visit it, it uses Cloudflare Web Analytics, which does not use cookies, does not record personally identifiable data and does not follow you across sites.`,
            `It only uses the browser's local storage (localStorage), which is necessary for it to work: your sign-in session, the language you chose and your preferences (for example how many copies to keep for trades). It is not used to track you and does not require consent.`,
            `Advertising: the site may show Google AdSense ads. Google may use cookies and identifiers to show and measure ads, including personalised ones. None of this is loaded until you press “Accept” in the box at the bottom of the page; if you decline you will see no ads. You can change your choice at any time from “Ad preferences” in the footer. Information on how Google uses data: policies.google.com/technologies/ads.`,
            `You can clear this data from your browser settings: you will need to sign in again.`,
          ],
        },
      ],
    },
    terms: {
      title: 'Terms of use',
      sections: [
        {
          p: [
            `${SITE.name} is a free, unofficial personal project. It is not affiliated with, endorsed by or sponsored by Bandai or Toei Animation. One Piece, the One Piece Card Game and related names, images and trademarks belong to their respective owners and are used only to identify cards.`,
            `Prices and tournament data come from third-party services (for example CardTrader, optcgapi, Egman Events) and are indicative: we do not guarantee they are correct, complete or up to date. Rules and banlists should be checked on the official website.`,
            `Some links to CardTrader are affiliate links: if you buy after using them, the site owner may receive a commission at no extra cost to you.`,
            `The service is provided "as is", with no guarantee of continuous availability; it may change or be discontinued. You are responsible for the data you enter and for keeping your account credentials safe. We recommend exporting your collection from time to time.`,
            `We may suspend accounts that abuse the service. Italian law applies. For any request: ${mail}.`,
          ],
        },
      ],
    },
  },
};
