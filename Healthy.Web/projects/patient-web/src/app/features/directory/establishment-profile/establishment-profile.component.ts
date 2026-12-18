import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import { Api, EstablishmentPublicProfile, getEstablishmentPublicProfile } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import { NoticeComponent, StatusBadgeComponent } from '@healthy/shared/ui';

import { DirectoryReferentials } from '../directory-referentials';
import { RecordActionsComponent } from '../record-actions/record-actions.component';
import { SiteCardComponent } from '../site-card/site-card.component';

/**
 * Fiche publique d'un établissement (US-024) : sites, horaires, point de repère, moyens de paiement, praticiens publiés (liens
 * vers leur fiche) et mention « CMU acceptée » pour un établissement conventionné (D9). Fiche non publiée : message traduit.
 */
@Component({
  selector: 'hy-establishment-profile',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, NoticeComponent, StatusBadgeComponent, RecordActionsComponent, SiteCardComponent],
  template: `
    <section class="establishment">
      @if (loading()) {
        <p class="establishment__loading" role="status">{{ 'directory.common.loading' | transloco }}</p>
      } @else if (notFound()) {
        <app-ui-notice severity="warning" class="establishment__not-found">{{ notFoundMessage() }}</app-ui-notice>
        <a mat-stroked-button class="establishment__back" routerLink="/search">{{ 'directory.professional.backToSearch' | transloco }}</a>
      } @else if (error(); as message) {
        <app-ui-notice severity="danger" class="establishment__error">
          {{ message }}
          <button mat-button type="button" class="establishment__retry" (click)="load()">{{ 'directory.common.retry' | transloco }}</button>
        </app-ui-notice>
      } @else if (profile(); as e) {
        <header class="establishment__header">
          <h1 class="establishment__title">{{ e.name }}</h1>
          <p class="establishment__badges">
            @if (e.verified) {
              <app-ui-status-badge class="establishment__verified" severity="success" [label]="'directory.common.verifiedTitle' | transloco" />
            }
            @if (e.acceptsCmu) {
              <app-ui-status-badge class="establishment__cmu" severity="info" [label]="'directory.establishment.cmuAccepted' | transloco" />
            }
          </p>
          @if (services()) {
            <p class="establishment__services">{{ services() }}</p>
          }
          <hy-record-actions kind="establishment" [recordId]="e.id ?? ''" />
        </header>

        <section class="establishment__sites">
          <h2>{{ 'directory.establishment.sites' | transloco }}</h2>
          @for (site of e.sites; track site.id) {
            <hy-site-card [site]="site" />
          } @empty {
            <p>{{ 'directory.establishment.sitesEmpty' | transloco }}</p>
          }
        </section>

        <section class="establishment__practitioners-section">
          <h2>{{ 'directory.establishment.practitioners' | transloco }}</h2>
          @if ((e.practitioners ?? []).length === 0) {
            <p class="establishment__practitioners-empty">{{ 'directory.establishment.practitionersEmpty' | transloco }}</p>
          } @else {
            <ul class="establishment__practitioners">
              @for (practitioner of e.practitioners; track practitioner.id) {
                <li>
                  <a class="establishment__practitioner" [routerLink]="['/directory/professionals', practitioner.id]">{{ practitioner.displayName }}</a>
                  @if (practitioner.verified) {
                    <app-ui-status-badge severity="success" [label]="'directory.card.verified' | transloco" />
                  }
                </li>
              }
            </ul>
          }
        </section>

        @if ((e.acceptedPaymentMeans ?? []).length > 0) {
          <section class="establishment__payment">
            <h2>{{ 'directory.establishment.paymentMeans' | transloco }}</h2>
            <ul>
              @for (means of e.acceptedPaymentMeans; track means) {
                <li>{{ 'directory.payment.' + means | transloco }}</li>
              }
            </ul>
          </section>
        }
      }
    </section>
  `,
  styles: `
    .establishment {
      max-inline-size: 56rem;
      margin: 0 auto;
    }

    .establishment__title {
      margin: 0 0 var(--hy-space-8);
      font-family: var(--hy-font-family-brand);
      font-weight: var(--hy-font-weight-bold);
      font-size: 2rem;
      color: var(--hy-color-text-primary);
    }

    .establishment__badges {
      display: flex;
      flex-wrap: wrap;
      gap: var(--hy-space-8);
      margin: 0 0 var(--hy-space-8);
    }

    .establishment__services {
      margin: 0 0 var(--hy-space-12);
      color: var(--hy-color-text-secondary);
    }

    .establishment__sites {
      display: grid;
      gap: var(--hy-space-12);
    }

    .establishment__practitioners {
      display: grid;
      gap: var(--hy-space-8);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .establishment__practitioner {
      color: var(--hy-color-text-link);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablishmentProfileComponent {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly transloco = inject(TranslocoService);
  private readonly referentials = inject(DirectoryReferentials);

  protected readonly profile = signal<EstablishmentPublicProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notFoundMessage = signal('');
  protected readonly services = computed(() => (this.profile()?.services ?? []).map((code) => this.referentials.label('specialties', code)).join(', '));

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
      this.profile.set(await this.api.invoke(getEstablishmentPublicProfile, { establishmentId: this.id }));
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
