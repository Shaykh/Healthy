import { Component, DestroyRef, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatTableModule } from '@angular/material/table';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { catchError, EMPTY, finalize, map, switchMap, tap } from 'rxjs';

import { httpErrorDetail } from '../../../core/http/http-error.util';
import { BreadcrumbService } from '../../../core/navigation/breadcrumb.service';
import { ConfirmService } from '../../../shared/ui/confirm.service';
import { NotificationService } from '../../../shared/ui/notification.service';
import { StaffType } from '../models/staff.models';
import { StaffApiService } from '../staff-api.service';
import { StaffFormComponent } from '../staff-form/staff-form.component';
import type { StaffResponse, StaffWriteRequest } from '../models/staff.models';

@Component({
  selector: 'app-staff-detail',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatTableModule,
    StaffFormComponent,
    TranslocoPipe,
  ],
  templateUrl: './staff-detail.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './staff-detail.component.scss',
})
export class StaffDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(StaffApiService);
  private readonly messages = inject(NotificationService);
  private readonly confirm = inject(ConfirmService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly breadcrumb = inject(BreadcrumbService);
  private readonly transloco = inject(TranslocoService);

  readonly staff = signal<StaffResponse | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly editMode = signal(false);
  readonly saving = signal(false);

  readonly StaffType = StaffType;

  /** Colonnes du tableau du planning. */
  readonly scheduleColumns = ['day', 'start', 'end'];

  readonly scheduleRows = signal<{ dayKey: string; start: string; end: string }[]>([]);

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
            this.staff.set(null);
            this.scheduleRows.set([]);
            this.error.set(this.transloco.translate('staffDetail.invalidRoute'));
            this.loading.set(false);
            return EMPTY;
          }
          return this.api.getById(id).pipe(
            catchError((err: unknown) => {
              this.staff.set(null);
              this.scheduleRows.set([]);
              this.error.set(httpErrorDetail(err));
              return EMPTY;
            }),
            finalize(() => this.loading.set(false)),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (s) => {
          this.staff.set(s);
          this.error.set(null);
          this.breadcrumb.setDetailLabel(s.fullName);
          this.scheduleRows.set(
            (s.schedule ?? []).map((e) => ({
              dayKey: `staffForm.day${e.dayOfWeek}`,
              start: e.startTime,
              end: e.endTime,
            })),
          );
        },
      });
  }

  startEdit(): void {
    this.editMode.set(true);
  }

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
        next: (s) => {
          if (s.id === id) {
            this.staff.set(s);
            this.scheduleRows.set(
              (s.schedule ?? []).map((e) => ({
                dayKey: `staffForm.day${e.dayOfWeek}`,
                start: e.startTime,
                end: e.endTime,
              })),
            );
          }
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('staffDetail.toast.refreshFailed'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  onSave(body: StaffWriteRequest): void {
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
        next: (s) => {
          this.staff.set(s);
          this.editMode.set(false);
          this.breadcrumb.setDetailLabel(s.fullName);
          this.scheduleRows.set(
            (s.schedule ?? []).map((e) => ({
              dayKey: `staffForm.day${e.dayOfWeek}`,
              start: e.startTime,
              end: e.endTime,
            })),
          );
          this.messages.add({
            severity: 'success',
            summary: this.transloco.translate('staffDetail.toast.updateSuccess'),
            detail: s.fullName,
          });
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('staffDetail.toast.updateFailed'),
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
      message: this.transloco.translate('staffDetail.confirmDeleteMessage'),
      header: this.transloco.translate('staffDetail.confirmDeleteHeader'),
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
                summary: this.transloco.translate('staffDetail.toast.deleteSuccess'),
                detail: this.transloco.translate('staffDetail.toast.deleteDetail'),
              });
              void this.router.navigate(['/staff']);
            },
            error: (err: unknown) => {
              this.messages.add({
                severity: 'error',
                summary: this.transloco.translate('staffDetail.toast.deleteFailed'),
                detail: httpErrorDetail(err),
                life: 8000,
              });
            },
          });
      },
    });
  }

  back(): void {
    void this.router.navigate(['/staff']);
  }
}
