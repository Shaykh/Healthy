import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatTableModule } from '@angular/material/table';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import type { ReferentialItem } from '@healthy/shared/api';
import { httpErrorDetail } from '@healthy/shared/http';
import {
  EmptyStateComponent,
  FORM_FIELD_DEFAULTS,
  NotificationService,
  PageHeaderComponent,
  SectionCardComponent,
  StatusBadgeComponent,
  statusSeverity,
} from '@healthy/shared/ui';
import { REFERENTIAL_KINDS, ReferentialsService, type ReferentialKind } from '../referentials.service';

/** Référentiels de la plateforme (US-015) : liste par type, ajout, modification, activation et désactivation. */
@Component({
  selector: 'app-referential-list',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatTableModule,
    TranslocoPipe,
    EmptyStateComponent,
    PageHeaderComponent,
    SectionCardComponent,
    StatusBadgeComponent,
  ],
  providers: [FORM_FIELD_DEFAULTS],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './referential-list.component.html',
  styleUrl: './referential-list.component.scss',
})
export class ReferentialListComponent {
  private readonly api = inject(ReferentialsService);
  private readonly messages = inject(NotificationService);
  private readonly transloco = inject(TranslocoService);

  readonly kinds = REFERENTIAL_KINDS;
  /** Sévérité du badge d'un statut (règle 4 de la présentation des écrans). */
  readonly severity = statusSeverity;
  readonly columns = ['code', 'label', 'parentCode', 'requiresOrder', 'active', 'actions'];
  readonly kind = signal<ReferentialKind>('specialties');
  readonly items = signal<ReferentialItem[]>([]);
  readonly loading = signal(false);
  readonly editing = signal(false);

  readonly form = new FormGroup({
    code: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(64)] }),
    label: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(200)] }),
    parentCode: new FormControl('', { nonNullable: true }),
    requiresOrderRegistration: new FormControl(false, { nonNullable: true }),
    active: new FormControl(true, { nonNullable: true }),
  });

  constructor() {
    void this.load();
  }

  /** Change de référentiel et recharge la liste. */
  async selectKind(kind: ReferentialKind): Promise<void> {
    this.kind.set(kind);
    this.cancelEdit();
    await this.load();
  }

  /** Ouvre le formulaire d'ajout. */
  startAdd(): void {
    this.form.reset({ code: '', label: '', parentCode: '', requiresOrderRegistration: false, active: true });
    this.form.controls.code.enable();
    this.editing.set(true);
  }

  /** Ouvre le formulaire de modification (le code n'est pas modifiable). */
  startEdit(item: ReferentialItem): void {
    this.form.reset({
      code: item.code,
      label: item.label,
      parentCode: item.parentCode ?? '',
      requiresOrderRegistration: item.requiresOrderRegistration ?? false,
      active: item.active ?? true,
    });
    this.form.controls.code.disable();
    this.editing.set(true);
  }

  /** Ferme le formulaire. */
  cancelEdit(): void {
    this.editing.set(false);
  }

  /** Enregistre l'entrée ; un formulaire invalide n'envoie rien. */
  async save(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const v = this.form.getRawValue();
    const item: ReferentialItem = { code: v.code.trim(), label: v.label.trim(), active: v.active };
    if (v.parentCode.trim()) {
      item.parentCode = v.parentCode.trim();
    }
    if (this.kind() === 'professions') {
      item.requiresOrderRegistration = v.requiresOrderRegistration;
    }
    if (await this.upsert(item)) {
      this.editing.set(false);
      await this.load();
    }
  }

  /** Active ou désactive une entrée. */
  async toggleActive(item: ReferentialItem): Promise<void> {
    if (await this.upsert({ ...item, active: !(item.active ?? true) })) {
      await this.load();
    }
  }

  private async upsert(item: ReferentialItem): Promise<boolean> {
    try {
      await this.api.upsert(this.kind(), item);
      this.messages.add({ severity: 'success', summary: this.transloco.translate('referentials.saved'), detail: item.label });
      return true;
    } catch (err) {
      this.fail(err);
      return false;
    }
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    try {
      this.items.set(await this.api.list(this.kind()));
    } catch (err) {
      this.items.set([]);
      this.fail(err);
    } finally {
      this.loading.set(false);
    }
  }

  private fail(err: unknown): void {
    this.messages.add({
      severity: 'error',
      summary: this.transloco.translate('referentials.errorTitle'),
      detail: httpErrorDetail(err, this.transloco),
      life: 8000,
    });
  }
}
