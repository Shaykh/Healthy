import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { EMPTY } from 'rxjs';
import { catchError, finalize, map, switchMap, tap } from 'rxjs';

import { httpErrorDetail } from '../../../core/http/http-error.util';
import { BreadcrumbService } from '../../../core/navigation/breadcrumb.service';
import { ConfirmService } from '../../../shared/ui/confirm.service';
import { NotificationService } from '../../../shared/ui/notification.service';
import { PatientApiService } from '../patient-api.service';
import { PatientFormComponent } from '../patient-form/patient-form.component';
import type { PatientResponse, PatientWriteRequest } from '../models/patient.models';

@Component({
  selector: 'app-patient-detail',
  imports: [
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    PatientFormComponent,
    TranslocoPipe,
  ],
  templateUrl: './patient-detail.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './patient-detail.component.scss',
})
export class PatientDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PatientApiService);
  private readonly messages = inject(NotificationService);
  private readonly confirm = inject(ConfirmService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breadcrumb = inject(BreadcrumbService);
  private readonly transloco = inject(TranslocoService);

  readonly patient = signal<PatientResponse | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly editMode = signal(false);
  readonly saving = signal(false);

  constructor() {
    this.route.paramMap
      .pipe(
        map((pm) => pm.get('id')),
        tap(() => {
          this.loading.set(true);
          this.error.set(null);
          this.editMode.set(false);
        }),
        switchMap((id) => {
          if (!id) {
            this.patient.set(null);
            this.error.set('Invalid route.');
            this.loading.set(false);
            return EMPTY;
          }
          return this.api.getById(id).pipe(
            catchError((err: unknown) => {
              this.patient.set(null);
              this.error.set(httpErrorDetail(err));
              return EMPTY;
            }),
            finalize(() => this.loading.set(false)),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (p) => {
          this.patient.set(p);
          this.error.set(null);
          this.breadcrumb.setDetailLabel(p.fullName);
        },
      });
  }

  startEdit(): void {
    this.editMode.set(true);
  }

  /** Reload patient without full-page loading (discard edits). */
  cancelEdit(): void {
    this.editMode.set(false);
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      return;
    }
    this.api
      .getById(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (p) => {
          if (p.id === id) {
            this.patient.set(p);
          }
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('patientDetail.toast.refreshFailed'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  onSave(body: PatientWriteRequest): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      return;
    }
    this.saving.set(true);
    this.api
      .update(id, body)
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (p) => {
          this.patient.set(p);
          this.editMode.set(false);
          this.messages.add({
            severity: 'success',
            summary: this.transloco.translate('patientDetail.toast.updateSuccess'),
            detail: p.fullName,
          });
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('patientDetail.toast.updateFailed'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  confirmDelete(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      return;
    }
    this.confirm.confirm({
      message: this.transloco.translate('patientDetail.confirmDeleteMessage'),
      header: this.transloco.translate('patientDetail.confirmDeleteHeader'),
      icon: 'warning',
      danger: true,
      accept: () => {
        this.api
          .delete(id)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: () => {
              this.messages.add({
                severity: 'success',
                summary: this.transloco.translate('patientDetail.toast.deleteSuccess'),
                detail: this.transloco.translate('patientDetail.toast.deleteDetail'),
              });
              void this.router.navigate(['/patients']);
            },
            error: (err: unknown) => {
              this.messages.add({
                severity: 'error',
                summary: this.transloco.translate('patientDetail.toast.deleteFailed'),
                detail: httpErrorDetail(err),
                life: 8000,
              });
            },
          });
      },
    });
  }

  back(): void {
    void this.router.navigate(['/patients']);
  }
}
