import { Component, DestroyRef, TemplateRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { EMPTY, Subject, catchError, finalize, switchMap, tap } from 'rxjs';

import { httpErrorDetail } from '../../../core/http/http-error.util';
import { FORM_FIELD_DEFAULTS } from '../../../shared/ui/form-field-defaults';
import { NotificationService } from '../../../shared/ui/notification.service';
import { PAGINATOR_INTL_PROVIDER } from '../../../shared/ui/transloco-paginator-intl';
import { StaffType } from '../models/staff.models';
import { StaffApiService } from '../staff-api.service';
import { StaffFormComponent } from '../staff-form/staff-form.component';
import type { StaffResponse, StaffWriteRequest } from '../models/staff.models';

@Component({
  selector: 'app-staff-list',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatTableModule,
    MatToolbarModule,
    StaffFormComponent,
    TranslocoPipe,
  ],
  providers: [FORM_FIELD_DEFAULTS, PAGINATOR_INTL_PROVIDER],
  templateUrl: './staff-list.component.html',
  styleUrl: './staff-list.component.scss',
})
export class StaffListComponent {
  private readonly api = inject(StaffApiService);
  private readonly router = inject(Router);
  private readonly messages = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly destroyRef = inject(DestroyRef);
  private readonly transloco = inject(TranslocoService);

  /** Gabarit du dialogue de création (formulaire Staff). */
  private readonly createDialog = viewChild.required<TemplateRef<unknown>>('createDialog');
  private createDialogRef: MatDialogRef<unknown> | null = null;

  private readonly loadRequest$ = new Subject<{ page: number; pageSize: number }>();

  /** Colonnes du tableau. */
  readonly columns = [
    'employeeNumber',
    'name',
    'staffType',
    'role',
    'department',
    'email',
    'phone',
    'actions',
  ];
  /** Tailles de page proposées par le paginateur. */
  readonly pageSizeOptions = [10, 20, 50];

  readonly rows = signal<StaffResponse[]>([]);
  readonly totalCount = signal(0);
  readonly loading = signal(false);
  readonly pageSize = signal(20);
  /** Index (0 pour la première ligne) du premier élément de la page affichée. */
  readonly first = signal(0);
  readonly searchInput = signal('');
  readonly searchQuery = signal('');
  readonly staffTypeInput = signal<string>('');
  readonly roleInput = signal('');
  readonly staffTypeQuery = signal<number | undefined>(undefined);
  readonly roleQuery = signal('');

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
            .pipe(
              // L'erreur est traitée ici, sur l'observable interne : le flux principal reste vivant
              // et les recherches, changements de page et rechargements suivants restent possibles.
              catchError((err: unknown) => {
                this.rows.set([]);
                this.totalCount.set(0);
                this.messages.add({
                  severity: 'error',
                  summary: this.transloco.translate('staff.toast.listErrorTitle'),
                  detail: httpErrorDetail(err, this.transloco),
                  life: 8000,
                });
                return EMPTY;
              }),
              finalize(() => this.loading.set(false)),
            ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((res) => {
        this.rows.set(res.items);
        this.totalCount.set(res.totalCount);
      });

    // Le paginateur Material n'émet pas d'événement à l'initialisation : la première page est demandée ici.
    this.loadPage(1, this.pageSize());
  }

  onSearchInput(event: Event): void {
    const v = (event.target as HTMLInputElement).value;
    this.searchInput.set(v);
    // Champ vidé alors qu'une recherche est appliquée : seule la recherche est retirée, les filtres
    // de type et de rôle déjà appliqués sont conservés (les saisies non validées ne sont pas appliquées).
    if (v.trim() === '' && this.searchQuery() !== '') {
      this.searchQuery.set('');
      this.first.set(0);
      this.loadPage(1, this.pageSize());
    }
  }

  onRoleInput(event: Event): void {
    const v = (event.target as HTMLInputElement).value;
    this.roleInput.set(v);
    // Même règle que la recherche : champ vidé alors qu'un filtre de rôle est appliqué, seul ce filtre est retiré.
    if (v.trim() === '' && this.roleQuery() !== '') {
      this.roleQuery.set('');
      this.first.set(0);
      this.loadPage(1, this.pageSize());
    }
  }

  onStaffTypeFilterChange(event: Event): void {
    const st = (event.target as HTMLSelectElement).value;
    this.staffTypeInput.set(st);
    // Une liste déroulante s'applique dès la sélection : seul le filtre de type change, la recherche et
    // le rôle déjà appliqués sont conservés (les saisies non validées ne sont pas appliquées).
    this.staffTypeQuery.set(st === '' ? undefined : Number(st));
    this.first.set(0);
    this.loadPage(1, this.pageSize());
  }

  onSearchSubmit(): void {
    this.searchQuery.set(this.searchInput().trim());
    const st = this.staffTypeInput();
    this.staffTypeQuery.set(st === '' ? undefined : Number(st));
    this.roleQuery.set(this.roleInput().trim());
    this.first.set(0);
    this.loadPage(1, this.pageSize());
  }

  /** Changement de page ou de taille de page (pagination serveur). */
  onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.first.set(event.pageIndex * event.pageSize);
    this.loadPage(event.pageIndex + 1, event.pageSize);
  }

  private loadPage(page: number, pageSize: number): void {
    this.loadRequest$.next({ page, pageSize });
  }

  openCreate(): void {
    this.createDialogRef = this.dialog.open(this.createDialog(), {
      width: 'min(40rem, 95vw)',
      autoFocus: 'first-tabbable',
      restoreFocus: true,
    });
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
          this.closeCreateDialog();
          this.refreshTable();
        },
        error: (err: unknown) => {
          this.messages.add({
            severity: 'error',
            summary: this.transloco.translate('staff.toast.createErrorTitle'),
            detail: httpErrorDetail(err, this.transloco),
            life: 8000,
          });
        },
      });
  }

  onCreateCancelled(): void {
    this.closeCreateDialog();
  }

  private closeCreateDialog(): void {
    this.createDialogRef?.close();
    this.createDialogRef = null;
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
