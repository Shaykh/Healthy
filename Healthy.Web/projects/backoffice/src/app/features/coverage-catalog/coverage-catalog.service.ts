import { Injectable, inject } from '@angular/core';

import {
  Api,
  adminImportCoverageCatalog,
  listCoverageCatalogVersions,
  type CoverageCatalogImport,
  type CoverageCatalogVersionSummary,
} from '@healthy/shared/api';

/** Import et historique du catalogue de couverture CMU (US-028, D9) ; réservé à `platform_admin`. */
@Injectable({ providedIn: 'root' })
export class CoverageCatalogService {
  private readonly api = inject(Api);

  /** Versions importées, de la plus récente (en vigueur) à la plus ancienne. */
  listVersions(): Promise<CoverageCatalogVersionSummary[]> {
    return this.api.invoke(listCoverageCatalogVersions);
  }

  /** Importe une version du catalogue ; chaque appel porte sa propre clé d'idempotence. */
  async import(body: CoverageCatalogImport): Promise<void> {
    await this.api.invoke(adminImportCoverageCatalog, { 'Idempotency-Key': crypto.randomUUID(), body });
  }
}
