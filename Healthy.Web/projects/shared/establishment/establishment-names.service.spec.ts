import { TestBed } from '@angular/core/testing';

import { Api } from '@healthy/shared/api';

import { EstablishmentNamesService } from './establishment-names.service';

describe('EstablishmentNamesService (D16)', () => {
  let invoke: ReturnType<typeof vi.fn>;
  let service: EstablishmentNamesService;

  beforeEach(() => {
    invoke = vi.fn();
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: { invoke } }] });
    service = TestBed.inject(EstablishmentNamesService);
  });

  it('Given_Establishments_When_Loaded_Then_NamesAreResolved', async () => {
    invoke.mockResolvedValue([{ id: 'a', kind: 'clinic', name: 'Clinique A', status: 'published' }]);

    await service.load();

    expect(service.nameOf('a')).toBe('Clinique A');
    expect(service.summaries()).toHaveLength(1);
  });

  it('Given_UnknownId_When_NameOf_Then_FallsBackToTheId', async () => {
    invoke.mockResolvedValue([]);

    await service.load();

    expect(service.nameOf('zzz')).toBe('zzz');
  });

  it('Given_ApiFailure_When_Loaded_Then_ListStaysEmpty', async () => {
    invoke.mockRejectedValue(new Error('down'));

    await service.load();

    expect(service.summaries()).toEqual([]);
  });
});
