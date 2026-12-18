import { leafletFrom } from './leaflet-loader';

import type { LeafletApi } from './leaflet-loader';

describe('leafletFrom', () => {
  const api = { map: () => undefined } as unknown as LeafletApi;

  it('Given_ABundledCommonJsModule_When_Resolved_Then_TheDefaultExportIsUsed', () => {
    // Bundle de production : le module UMD de Leaflet n'expose que `default` (constat de recette, ANO-14-03).
    expect(leafletFrom({ default: api })).toBe(api);
  });

  it('Given_AModuleWithNamedExports_When_Resolved_Then_ItIsUsedAsIs', () => {
    expect(leafletFrom(api)).toBe(api);
  });
});
