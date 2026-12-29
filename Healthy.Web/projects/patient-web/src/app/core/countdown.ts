import { computed, signal } from '@angular/core';

import { Ticker } from './ticker';

/**
 * Compte à rebours d'une retenue, depuis la durée restante rendue par le serveur : l'horloge de l'appareil n'intervient pas.
 * `onElapsed` est appelé une fois à zéro (l'état est alors relu au serveur).
 */
export class Countdown {
  private readonly left = signal(0);
  private stopTick: (() => void) | null = null;
  private disposed = false;

  readonly remaining = computed(() => this.left());
  readonly text = computed(() => `${Math.floor(this.left() / 60)}:${String(this.left() % 60).padStart(2, '0')}`);

  constructor(
    private readonly ticker: Ticker,
    private readonly onElapsed: () => void,
  ) {}

  /** (Re)démarre pour `seconds` secondes ; absent ou nul, rien ne tourne. */
  start(seconds: number | undefined): void {
    this.stop();
    const end = this.ticker.now() + (seconds ?? 0) * 1000;
    this.left.set(Math.max(0, seconds ?? 0));
    if (this.left() === 0 || this.disposed) {
      return;
    }
    const tick = (): void => {
      this.left.set(Math.max(0, Math.ceil((end - this.ticker.now()) / 1000)));
      if (this.left() === 0) {
        this.onElapsed();
      } else {
        this.stopTick = this.ticker.later(1000, tick);
      }
    };
    this.stopTick = this.ticker.later(1000, tick);
  }

  stop(): void {
    this.stopTick?.();
  }

  /** Écran quitté : plus aucune échéance, même si une réponse tardive relance le compte à rebours. */
  dispose(): void {
    this.disposed = true;
    this.stop();
  }
}
