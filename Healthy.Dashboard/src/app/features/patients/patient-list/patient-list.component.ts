import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { ToolbarModule } from 'primeng/toolbar';
import { Subject, finalize, switchMap, tap } from 'rxjs';

import { httpErrorDetail } from '../../../core/http/http-error.util';
import { PatientApiService } from '../patient-api.service';
import { PatientFormComponent } from '../patient-form/patient-form.component';
import type { PatientResponse, PatientWriteRequest } from '../models/patient.models';

@Component({
  selector: 'app-patient-list',
  imports: [
    DatePipe,
    TableModule,
    ButtonModule,
    InputTextModule,
    ToolbarModule,
    DialogModule,
    PatientFormComponent,
    TranslocoPipe,
  ],
  templateUrl: './patient-list.component.html',
  styleUrl: './patient-list.component.scss',
})
export class PatientListComponent {
  private readonly api = inject(PatientApiService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly transloco = inject(TranslocoService);

  /** Drives list loads; switchMap cancels stale requests when page/search changes quickly. */
  private readonly loadRequest$ = new Subject<{ page: number; pageSize: number }>();

  readonly rows = signal<PatientResponse[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(false);
  readonly pageSize = signal(20);
  readonly first = signal(0);
  readonly searchInput = signal('');
  readonly searchQuery = signal('');

  readonly createDialogVisible = signal(false);
  readonly createSaving = signal(false);

  constructor() {
    this.loadRequest$
      .pipe(
        tap(() => this.loading.set(true)),
        switchMap(({ page, pageSize }) =>
          this.api
            .list({
              search: this.searchQuery() || undefined,
              page,
              pageSize,
            })
            .pipe(finalize(() => this.loading.set(false))),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (res) => {
          this.rows.set(res.items);
          this.totalCount.set(res.totalCount);
        },
        error: (err: unknown) => {
          this.rows.set([]);
          this.totalCount.set(0);
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('patients.toast.listErrorTitle'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  onSearchInput(event: Event): void {
    const v = (event.target as HTMLInputElement).value;
    this.searchInput.set(v);
  }

  onSearchSubmit(): void {
    this.searchQuery.set(this.searchInput().trim());
    this.first.set(0);
    this.loadPage(1, this.pageSize());
  }

  onLazyLoad(event: TableLazyLoadEvent): void {
    const rows = event.rows ?? 20;
    const page = Math.floor((event.first ?? 0) / rows) + 1;
    this.pageSize.set(rows);
    this.first.set(event.first ?? 0);
    this.loadPage(page, rows);
  }

  private loadPage(page: number, pageSize: number): void {
    this.loadRequest$.next({ page, pageSize });
  }

  openCreate(): void {
    this.createDialogVisible.set(true);
  }

  onCreateSave(body: PatientWriteRequest): void {
    this.createSaving.set(true);
    this.api
      .create(body)
      .pipe(
        finalize(() => this.createSaving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (p) => {
          this.messages.add({
            severity: 'success',
            summary: this.transloco.translate('patients.toast.createSuccessTitle'),
            detail: p.fullName,
          });
          this.createDialogVisible.set(false);
          this.refreshTable();
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('patients.toast.createErrorTitle'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  onCreateCancelled(): void {
    this.createDialogVisible.set(false);
  }

  private refreshTable(): void {
    const rows = this.pageSize();
    const page = Math.floor(this.first() / rows) + 1;
    this.loadPage(page, rows);
  }

  viewPatient(id: string): void {
    void this.router.navigate(['/patients', id]);
  }
}
