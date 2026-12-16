import { Component } from '@angular/core';
import { Auth } from '../../core/auth';
import { TPipe } from '../../core/i18n/t.pipe';
import { Footer } from '../../shared/footer/footer';
import { Login } from '../login/login';

/** Pagina iniziale pubblica: presentazione a sinistra, accesso a destra (su telefono prima l'accesso). */
@Component({
  selector: 'app-landing',
  imports: [Login, Footer, TPipe],
  templateUrl: './landing.html',
  styleUrl: './landing.css',
})
export class Landing {
  constructor(readonly auth: Auth) {}

  readonly features = [
    { title: 'Collezione e set', text: 'Segna le copie che possiedi, versione per versione, e vedi cosa ti manca per completare ogni set.' },
    { title: 'Mazzi e regole', text: 'Costruisci mazzi con regole e banlist ufficiali, prova la mano iniziale e stampa i proxy.' },
    { title: 'Prezzi e portafoglio', text: 'Il valore della tua collezione nel tempo, prezzi CardTrader, wishlist e lista scambi.' },
    { title: 'Top deck', text: 'Confronta i mazzi dei tornei con le tue carte e vedi quanto ti manca per costruirli.' },
  ];
}
