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
import { StaffType } from '../models/staff.models';
import { StaffApiService } from '../staff-api.service';
import { StaffFormComponent } from '../staff-form/staff-form.component';
import type { StaffResponse, StaffWriteRequest } from '../models/staff.models';

@Component({
  selector: 'app-staff-list',
  imports: [
    TableModule,
    ButtonModule,
    InputTextModule,
    ToolbarModule,
    DialogModule,
    StaffFormComponent,
    TranslocoPipe,
  ],
  templateUrl: './staff-list.component.html',
  styleUrl: './staff-list.component.scss',
})
export class StaffListComponent {
  private readonly api = inject(StaffApiService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly transloco = inject(TranslocoService);

  private readonly loadRequest$ = new Subject<{ page: number; pageSize: number }>();

  readonly rows = signal<StaffResponse[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(false);
  readonly pageSize = signal(20);
  readonly first = signal(0);
  readonly searchInput = signal('');
  readonly searchQuery = signal('');
  readonly staffTypeInput = signal<string>('');
  readonly roleInput = signal('');
  readonly staffTypeQuery = signal<number | undefined>(undefined);
  readonly roleQuery = signal('');

  readonly createDialogVisible = signal(false);
  readonly createSaving = signal(false);

  readonly StaffType = StaffType;

  constructor() {
    this.loadRequest$
      .pipe(
        tap(() => this.loading.set(true)),
        switchMap(({ page, pageSize }) =>
          this.api
            .list({
              search: this.searchQuery() || undefined,
              staffType: this.staffTypeQuery(),
              role: this.roleQuery() || undefined,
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
            summary: this.transloco.translate('staff.toast.listErrorTitle'),
            detail: httpErrorDetail(err),
            life: 8000,
          });
        },
      });
  }

  onSearchInput(event: Event): void {
    this.searchInput.set((event.target as HTMLInputElement).value);
  }

  onRoleInput(event: Event): void {
    this.roleInput.set((event.target as HTMLInputElement).value);
  }

  onStaffTypeFilterChange(event: Event): void {
    this.staffTypeInput.set((event.target as HTMLSelectElement).value);
  }

  onSearchSubmit(): void {
    this.searchQuery.set(this.searchInput().trim());
    const st = this.staffTypeInput();
    this.staffTypeQuery.set(st === '' ? undefined : Number(st));
    this.roleQuery.set(this.roleInput().trim());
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

  onCreateSave(body: StaffWriteRequest): void {
    this.createSaving.set(true);
    this.api
      .create(body)
      .pipe(
        finalize(() => this.createSaving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (s) => {
          this.messages.add({
            severity: 'success',
            summary: this.transloco.translate('staff.toast.createSuccessTitle'),
            detail: s.fullName,
          });
          this.createDialogVisible.set(false);
          this.refreshTable();
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('staff.toast.createErrorTitle'),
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

  viewStaff(id: string): void {
    void this.router.navigate(['/staff', id]);
  }
}
