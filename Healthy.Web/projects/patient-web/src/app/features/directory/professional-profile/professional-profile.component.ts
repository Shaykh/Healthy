import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, getProfessionalPublicProfile, ProfessionalPublicProfile } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { NoticeComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { DirectoryReferentials } from '../directory-referentials';
import { RecordActionsComponent } from '../record-actions/record-actions.component';
import { SiteCardComponent } from '../site-card/site-card.component';

/**
 * Fiche publique d'un praticien (US-023, RG-025, RG-026) : badge « vérifié », spécialités, actes avec durée, tarif, acompte et
 * prise en charge CMU, tarif « à partir de », lieux de chaque établissement, moyens de paiement, favori et partage. Aucun
 * créneau avant l'itération 15 (D1) : une mention l'explique. Fiche non publiée : message traduit (`directory.not_found`).
 */
@Component({
  selector: 'hy-professional-profile',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, StatusBadgeComponent, RecordActionsComponent, SiteCardComponent],
  template: `
    <section class="professional">
      @if (loading()) {
        <p class="professional__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
      } @else if (notFound()) {
        <app-ui-notice severity="warning" class="professional__not-found">{{ notFoundMessage() }}</app-ui-notice>
        <a mat-stroked-button class="professional__back" routerLink="/search">{{ 'directory.professional.backToSearch' | transloco }}</a>
      } @else if (error(); as message) {
        <app-ui-notice severity="danger" class="professional__error">
          {{ message }}
          <button mat-button type="button" class="professional__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button>
        </app-ui-notice>
      } @else if (profile(); as p) {
        <header class="professional__header">
          <h1 class="professional__title">{{ p.displayName }}</h1>
          @if (p.verified) {
            <app-ui-status-badge class="professional__verified" severity="success" [label]="'directory.common.verifiedTitle' | transloco" />
          }
          @if (specialties()) {
            <p class="professional__specialties">{{ specialties() }}</p>
          }
          @if (p.feeMinXof !== undefined) {
            <p class="professional__fee-from">{{ 'directory.professional.feeFrom' | transloco: { fee: p.feeMinXof } }}</p>
          }
          <hy-record-actions kind="professional" [recordId]="p.id ?? ''" />
        </header>

        @if (p.bio) {
          <section class="professional__about">
            <h2>{{ 'directory.professional.about' | transloco }}</h2>
            <p class="professional__bio">{{ p.bio }}</p>
          </section>
        }

        <section class="professional__acts-section">
          <h2>{{ 'directory.professional.acts' | transloco }}</h2>
          @if ((p.acts ?? []).length === 0) {
            <p class="professional__acts-empty">{{ 'directory.professional.actsEmpty' | transloco }}</p>
          } @else {
            <ul class="professional__acts">
              @for (act of p.acts; track act.id) {
                <li class="professional__act">
                  <span class="professional__act-label">{{ act.label }}</span>
                  @if (act.durationMinutes !== undefined) {
                    <span>{{ 'directory.professional.actDuration' | transloco: { minutes: act.durationMinutes } }}</span>
                  }
                  <span class="professional__act-fee">{{ 'directory.professional.actFee' | transloco: { fee: act.feeXof } }}</span>
                  @if (act.depositXof) {
                    <span class="professional__act-deposit">{{ 'directory.professional.actDeposit' | transloco: { fee: act.depositXof } }}</span>
                  }
                  @if (act.cmuCovered) {
                    <app-ui-status-badge class="professional__act-cmu" severity="info" [label]="'directory.professional.actCmu' | transloco" />
                  }
                </li>
              }
            </ul>
          }
          <p class="professional__no-slots">{{ 'directory.professional.noSlots' | transloco }}</p>
        </section>

        <section class="professional__sites">
          <h2>{{ 'directory.professional.sites' | transloco }}</h2>
          @for (site of p.practiceSites; track site.id) {
            <hy-site-card [site]="site" />
          } @empty {
            <p>{{ 'directory.professional.sitesEmpty' | transloco }}</p>
          }
        </section>

        @if ((p.acceptedPaymentMeans ?? []).length > 0) {
          <section class="professional__payment">
            <h2>{{ 'directory.professional.paymentMeans' | transloco }}</h2>
            <ul>
              @for (means of p.acceptedPaymentMeans; track means) {
                <li>{{ 'directory.payment.' + means | transloco }}</li>
              }
            </ul>
          </section>
        }
      }
    </section>
  `,
  styles: `
    .professional {
      max-inline-size: 56rem;
      margin: 0 auto;
    }

    .professional__title {
      margin: 0 0 var(--hy-space-8);
      font-family: var(--hy-font-family-brand);
      font-weight: var(--hy-font-weight-bold);
      font-size: 2rem;
      color: var(--hy-color-text-primary);
    }

    .professional__specialties {
      margin: var(--hy-space-8) 0;
      color: var(--hy-color-text-secondary);
    }

    .professional__fee-from {
      margin: 0 0 var(--hy-space-12);
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__acts {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-12);
      padding: 0;
      list-style: none;
    }

    .professional__act {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--hy-space-12);
      padding: var(--hy-space-12) var(--hy-space-16);
      border: 1px solid var(--hy-color-border-default);
      border-radius: var(--hy-radius-md);
      background: var(--hy-color-surface-default);
    }

    .professional__act-label {
      flex: 1 1 12rem;
      font-weight: var(--hy-font-weight-semibold);
    }

    .professional__no-slots {
      color: var(--hy-color-text-secondary);
    }

    .professional__sites {
      display: grid;
      gap: var(--hy-space-12);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfessionalProfileComponent {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly transloco = inject(TranslocoService);
  private readonly referentials = inject(DirectoryReferentials);

  protected readonly profile = signal<ProfessionalPublicProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notFoundMessage = signal('');
  protected readonly specialties = computed(() =>
    (this.profile()?.specialties ?? []).map((code) => this.referentials.label('specialties', code)).join(', '),
  );

  private id = '';

  constructor() {
    void this.referentials.load();
    this.route.paramMap.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe((params) => {
      this.id = params.get('id') as string;
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.notFound.set(false);
    this.error.set(null);
    this.profile.set(null);
    try {
      this.profile.set(await this.api.invoke(getProfessionalPublicProfile, { professionalId: this.id }));
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.notFoundMessage.set(httpErrorDetail(err, this.transloco));
        this.notFound.set(true);
      } else {
        this.error.set(httpErrorDetail(err, this.transloco));
      }
    } finally {
      this.loading.set(false);
    }
  }
}
