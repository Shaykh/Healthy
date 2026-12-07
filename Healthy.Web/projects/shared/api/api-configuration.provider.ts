import { EnvironmentProviders, inject, makeEnvironmentProviders } from '@angular/core';

import { GATEWAY_CONFIG } from '@healthy/shared/http';

import { ApiConfiguration } from './src/generated/api-configuration';

/**
 * Fournit la configuration du client d'API généré : l'URL racine est l'URL de la Gateway de `GATEWAY_CONFIG`
 * (sans barre finale ; vide, les appels restent relatifs à l'origine de l'application). L'application fournit
 * `GATEWAY_CONFIG` avant d'enregistrer ce fournisseur.
 */
export function provideHealthyApi(): EnvironmentProviders {
  return makeEnvironmentProviders([
    {
      provide: ApiConfiguration,
      useFactory: (): ApiConfiguration => {
        const configuration = new ApiConfiguration();
        configuration.rootUrl = (inject(GATEWAY_CONFIG).gatewayUrl ?? '').replace(/\/$/, '');
        return configuration;
      },
    },
  ]);
}
