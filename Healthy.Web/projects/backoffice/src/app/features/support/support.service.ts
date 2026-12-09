import { Injectable, inject } from '@angular/core';

import { Api, supportSearchProfessionals, type SupportProfessionalAccount } from '@healthy/shared/api';

/** Assistance : recherche d'un compte professionnel par e-mail (US-016 partielle, RG-019 ; consultation journalisée côté serveur). */
@Injectable({ providedIn: 'root' })
export class SupportService {
  private readonly api = inject(Api);

  /** Comptes correspondant à l'e-mail ; liste vide si aucun. */
  searchProfessionals(email: string): Promise<SupportProfessionalAccount[]> {
    return this.api.invoke(supportSearchProfessionals, { email: email.trim() });
  }
}
