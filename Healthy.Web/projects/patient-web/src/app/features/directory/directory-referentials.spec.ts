import { TestBed } from '@angular/core/testing';

import { listReferentials } from '@healthy/shared/api';

import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { problem } from '../../testing/problem';
import { DirectoryReferentials } from './directory-referentials';

describe('DirectoryReferentials', () => {
  let api: FakeApi;

  beforeEach(() => {
    api = new FakeApi().on(listReferentials, (p: { kind: string }) => {
      switch (p.kind) {
        case 'specialties':
          return [{ code: 'pediatrics', label: 'Pédiatrie' }];
        case 'communes':
          return [{ code: 'yopougon', label: 'Yopougon' }];
        default:
          return [
            { code: 'yopougon-sicogi', label: 'Sicogi', parentCode: 'yopougon' },
            { code: 'cocody-riviera', label: 'Riviera', parentCode: 'cocody' },
          ];
      }
    });
    TestBed.configureTestingModule({ providers: [provideFakeApi(api)] });
  });

  it('Given_Referentials_When_Loaded_Then_CodesAreTranslatedToLabels', async () => {
    const referentials = TestBed.inject(DirectoryReferentials);

    await referentials.load();

    expect(referentials.label('specialties', 'pediatrics')).toBe('Pédiatrie');
    expect(referentials.label('communes', 'yopougon')).toBe('Yopougon');
    expect(referentials.label('neighbourhoods', 'cocody-riviera')).toBe('Riviera');
  });

  it('Given_AnUnknownCode_When_Translated_Then_TheCodeItselfIsReturned', async () => {
    const referentials = TestBed.inject(DirectoryReferentials);
    await referentials.load();

    expect(referentials.label('specialties', 'unknown')).toBe('unknown');
    expect(referentials.label('communes', undefined)).toBe('');
  });

  it('Given_ACommune_When_ListingItsNeighbourhoods_Then_OnlyItsOwnAreReturned', async () => {
    const referentials = TestBed.inject(DirectoryReferentials);
    await referentials.load();

    expect(referentials.neighbourhoodsOf('yopougon').map((n) => n.code)).toEqual(['yopougon-sicogi']);
    expect(referentials.neighbourhoodsOf('')).toEqual([]);
  });

  it('Given_ALoadedReferential_When_LoadedAgain_Then_NoNewRequestIsMade', async () => {
    const referentials = TestBed.inject(DirectoryReferentials);
    await referentials.load();

    await referentials.load();

    expect(api.paramsOf(listReferentials)).toHaveLength(3);
  });

  it('Given_AFailingReferential_When_Loaded_Then_TheScreenStillWorksWithoutLabels', async () => {
    api.on(listReferentials, () => {
      throw problem(500, 'common.internal');
    });
    const referentials = TestBed.inject(DirectoryReferentials);

    await referentials.load();

    expect(referentials.specialties()).toEqual([]);
    expect(referentials.label('specialties', 'pediatrics')).toBe('pediatrics');
  });
});
