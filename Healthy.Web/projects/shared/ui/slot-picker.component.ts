import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Slot } from '@healthy/shared/api';

import { abidjanDayKey, abidjanDayLabel, abidjanTime, addDays, DayKey } from './abidjan-time';

/**
 * Sélecteur de créneaux (US-030, D10) : une rangée de jours (7, ou 3 en mode « données réduites »), puis les heures libres du jour
 * choisi, en heure d'Abidjan (RG-048). Le composant n'appelle aucune API : l'appelant fournit les créneaux de la fenêtre et reçoit
 * le créneau choisi. Un jour sans créneau est désactivé, jamais masqué ; le jour courant de la sélection est annoncé (`aria-pressed`).
 * Les boutons « Jours précédents » et « Jours suivants » demandent à l'appelant de déplacer la fenêtre (ANO-15-004) : il en garde
 * les bornes (`canGoBack`, `canGoForward`) et relit les créneaux.
 */
@Component({
  selector: 'app-ui-slot-picker',
  imports: [TranslocoPipe],
  template: `
    <div class="slot-picker">
      <div class="slot-picker__nav">
        <button type="button" class="slot-picker__previous" [disabled]="loading() || !canGoBack()" (click)="previousWindow.emit()">
          {{ 'ui.slotPicker.previous' | transloco }}
        </button>
        <button type="button" class="slot-picker__next" [disabled]="loading() || !canGoForward()" (click)="nextWindow.emit()">
          {{ 'ui.slotPicker.next' | transloco }}
        </button>
      </div>
      @if (loading()) {
        <p class="slot-picker__loading" role="status">{{ 'ui.slotPicker.loading' | transloco }}</p>
      } @else {
        <div class="slot-picker__days" role="group" [attr.aria-label]="'ui.slotPicker.days' | transloco">
          @for (day of dayList(); track day.key) {
            <button
              type="button"
              class="slot-picker__day"
              [disabled]="day.count === 0"
              [attr.aria-pressed]="day.key === selectedDay()"
              (click)="selectedDay.set(day.key)"
            >
              <span class="slot-picker__day-label">{{ day.label }}</span>
              <span class="slot-picker__day-count">{{ 'ui.slotPicker.count' | transloco: { count: day.count } }}</span>
            </button>
          }
        </div>
        @if (slots().length === 0) {
          <p class="slot-picker__empty">{{ 'ui.slotPicker.empty' | transloco }}</p>
        } @else {
          <div class="slot-picker__slots" role="group" [attr.aria-label]="'ui.slotPicker.times' | transloco">
            @for (item of daySlots(); track item.slot.id) {
              <button
                type="button"
                class="slot-picker__slot"
                [attr.aria-pressed]="item.slot.id === (selectedSlotId() ?? chosenId())"
                (click)="choose(item.slot)"
              >
                {{ item.time }}
              </button>
            }
          </div>
        }
      }
    </div>
  `,
  styles: `
    .slot-picker__nav {
      display: flex;
      justify-content: space-between;
      gap: var(--hy-space-8);
      margin-block-end: var(--hy-space-8);
    }

    .slot-picker__previous,
    .slot-picker__next {
      min-block-size: 2.75rem;
      padding: var(--hy-space-8) var(--hy-space-12);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-primary-default);
      font: inherit;
      cursor: pointer;
    }

    .slot-picker__previous:disabled,
    .slot-picker__next:disabled {
      cursor: not-allowed;
      color: var(--hy-color-text-muted);
      background: var(--hy-color-surface-sunken);
    }

    .slot-picker__previous:focus-visible,
    .slot-picker__next:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .slot-picker__days,
    .slot-picker__slots {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
      margin-block-end: var(--hy-space-12);
    }

    /* Colonnes égales : les 7 jours tiennent sur une ligne dans une page de 56rem, sans jour isolé (ANO-16-006). */
    .slot-picker__days {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(6.5rem, 1fr));
    }

    .slot-picker__day,
    .slot-picker__slot {
      min-block-size: 2.75rem;
      padding: var(--hy-space-8) var(--hy-space-12);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
      color: var(--hy-color-text-primary);
      font: inherit;
      cursor: pointer;
    }

    .slot-picker__day {
      display: flex;
      flex-direction: column;
      align-items: center;
      padding-inline: var(--hy-space-4);
    }

    .slot-picker__day-label {
      font-size: 0.875rem;
    }

    .slot-picker__day-count {
      font-size: 0.75rem;
      color: var(--hy-color-text-secondary);
    }

    .slot-picker__day:disabled {
      cursor: not-allowed;
      color: var(--hy-color-text-muted);
      background: var(--hy-color-surface-sunken);
    }

    .slot-picker__day[aria-pressed='true'],
    .slot-picker__slot[aria-pressed='true'] {
      border-color: var(--hy-color-primary-default);
      background: var(--hy-color-primary-container);
      color: var(--hy-color-primary-on-container);
      font-weight: var(--hy-font-weight-bold);
    }

    .slot-picker__day:focus-visible,
    .slot-picker__slot:focus-visible {
      outline: 2px solid var(--hy-color-border-focus);
      outline-offset: 2px;
    }

    .slot-picker__empty,
    .slot-picker__loading {
      color: var(--hy-color-text-secondary);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SlotPickerComponent {
  private readonly transloco = inject(TranslocoService);

  /** Créneaux libres de la fenêtre (le serveur ne sert que l'état `free`). */
  readonly slots = input.required<Slot[]>();
  /** Premier jour de la fenêtre (`AAAA-MM-JJ`, jour d'Abidjan). */
  readonly from = input.required<DayKey>();
  /** Nombre de jours affichés : 7, ou 3 en mode « données réduites » (D10). */
  readonly days = input(7);
  /** Chargement en cours : un message d'état remplace les jours. */
  readonly loading = input(false);
  /** Créneau choisi (affiché comme sélectionné). */
  readonly selectedSlotId = input<string | null>(null);

  /** Une fenêtre précède celle-ci (faux pour la fenêtre qui commence aujourd'hui). */
  readonly canGoBack = input(false);
  /** Une fenêtre suit celle-ci (faux au-delà de l'horizon de réservation). */
  readonly canGoForward = input(true);

  /** Créneau choisi par la visiteuse. */
  readonly slotSelected = output<Slot>();
  /** Demande de la fenêtre précédente. */
  readonly previousWindow = output<void>();
  /** Demande de la fenêtre suivante. */
  readonly nextWindow = output<void>();

  protected readonly selectedDay = signal<DayKey | null>(null);
  protected readonly chosenId = signal<string | null>(null);
  private readonly lang = signal(this.transloco.getActiveLang());

  protected readonly dayList = computed(() => {
    const lang = this.lang();
    const counts = new Map<DayKey, number>();
    for (const slot of this.slots()) {
      if (slot.start) {
        const key = abidjanDayKey(slot.start);
        counts.set(key, (counts.get(key) ?? 0) + 1);
      }
    }
    return Array.from({ length: this.days() }, (_, i) => {
      const key = addDays(this.from(), i);
      return { key, label: abidjanDayLabel(key, lang), count: counts.get(key) ?? 0 };
    });
  });

  protected readonly daySlots = computed(() => {
    const day = this.selectedDay();
    const lang = this.lang();
    return this.slots()
      .filter((slot) => !!slot.start && abidjanDayKey(slot.start) === day)
      .sort((a, b) => (a.start as string).localeCompare(b.start as string))
      .map((slot) => ({ slot, time: abidjanTime(slot.start as string, lang) }));
  });

  constructor() {
    this.transloco.langChanges$.subscribe((lang) => this.lang.set(lang));
    // Ouvre le premier jour qui a des créneaux quand la fenêtre ou les créneaux changent, sauf si le jour choisi en a encore.
    effect(() => {
      const list = this.dayList();
      untracked(() => {
        const current = this.selectedDay();
        if (!list.some((d) => d.key === current && d.count > 0)) {
          this.selectedDay.set(list.find((d) => d.count > 0)?.key ?? null);
        }
      });
    });
  }

  protected choose(slot: Slot): void {
    this.chosenId.set(slot.id ?? null);
    this.slotSelected.emit(slot);
  }
}
