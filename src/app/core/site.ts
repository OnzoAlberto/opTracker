/** Dati del sito usati da footer, pagine legali e SEO: da aggiornare qui, in un posto solo. */
export const SITE = {
  name: 'One Piece Collection',
  /** nome mostrato come titolare del sito e del trattamento dei dati */
  owner: 'Norberto',
  /** indirizzo per richieste sulla privacy e contatti */
  contactEmail: 'bazitcg@gmail.com',
  /** pagina Ko-fi */
  kofiUrl: 'https://ko-fi.com/C6R82CHY2P',
  /** token pubblico di Cloudflare Web Analytics (vuoto = statistiche spente) */
  analyticsToken: 'ab65627d651d42dcae537741ff18fb64',
  /** Google AdSense: ID editore (ca-pub-…) e ID del riquadro; vuoti = nessuna pubblicità */
  adsenseClient: 'ca-pub-3996562165255961',
  adsenseSlot: '4723719654',
  /** codice di affiliazione CardTrader (parametro share_code dei link) */
  cardtraderCode: 'alberto_obj',
  /** indirizzo pubblico del sito */
  url: 'https://onepiece-collection.onrender.com',
} as const;
