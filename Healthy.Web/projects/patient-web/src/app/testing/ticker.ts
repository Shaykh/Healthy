import { Provider } from '@angular/core';

import { Ticker, TICKER } from '../core/ticker';

/** Horloge de test : rien ne s'exécute avant un appel à {@link FakeTicker.advance}. */
export class FakeTicker implements Ticker {
  private time = 0;
  private pending: { at: number; action: () => void }[] = [];

  now(): number {
    return this.time;
  }

  later(milliseconds: number, action: () => void): () => void {
    const task = { at: this.time + milliseconds, action };
    this.pending.push(task);
    return () => {
      this.pending = this.pending.filter((other) => other !== task);
    };
  }

  /** Nombre de temporisations en attente. */
  get size(): number {
    return this.pending.length;
  }

  /** Avance le temps et exécute, dans l'ordre, ce qui est échu ; `settle` laisse les appels d'API aboutir entre deux échéances. */
  async advance(milliseconds: number, settle: () => Promise<void>): Promise<void> {
    const end = this.time + milliseconds;
    for (;;) {
      const next = this.pending.filter((task) => task.at <= end).sort((a, b) => a.at - b.at)[0];
      if (!next) {
        break;
      }
      this.pending = this.pending.filter((task) => task !== next);
      this.time = next.at;
      next.action();
      await settle();
    }
    this.time = end;
    await settle();
  }
}

export const provideFakeTicker = (ticker: FakeTicker): Provider => ({ provide: TICKER, useValue: ticker });
