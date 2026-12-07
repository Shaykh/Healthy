import { TestBed } from '@angular/core/testing';

import { ACTIVE_ESTABLISHMENT_STORAGE_KEY, ActiveEstablishmentService } from './active-establishment.service';

describe('ActiveEstablishmentService', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => {
    sessionStorage.clear();
    vi.restoreAllMocks();
  });

  it('Given_NothingStored_When_Created_Then_NoActiveEstablishment', () => {
    expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBeNull();
  });

  it('Given_StoredEstablishment_When_Created_Then_RestoredFromSessionStorage', () => {
    sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, 'est-1');

    expect(TestBed.inject(ActiveEstablishmentService).establishmentId()).toBe('est-1');
  });

  it('Given_Establishment_When_Set_Then_SignalUpdatedAndPersisted', () => {
    const service = TestBed.inject(ActiveEstablishmentService);

    service.set('est-2');

    expect(service.establishmentId()).toBe('est-2');
    expect(sessionStorage.getItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY)).toBe('est-2');
  });

  it('Given_ActiveEstablishment_When_Cleared_Then_SignalNullAndStorageEmptied', () => {
    const service = TestBed.inject(ActiveEstablishmentService);
    service.set('est-2');

    service.clear();

    expect(service.establishmentId()).toBeNull();
    expect(sessionStorage.getItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY)).toBeNull();
  });

  it('Given_BlankValue_When_Set_Then_TreatedAsNoEstablishment', () => {
    const service = TestBed.inject(ActiveEstablishmentService);

    service.set('   ');

    expect(service.establishmentId()).toBeNull();
  });

  it('Given_StorageThrows_When_SetAndCreated_Then_StillWorksInMemory', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('denied');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('denied');
    });
    const service = TestBed.inject(ActiveEstablishmentService);

    service.set('est-3');

    expect(service.establishmentId()).toBe('est-3');
  });
});

describe('ActiveEstablishmentService.reconcile (D11)', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => sessionStorage.clear());

  it('Given_NoMembership_When_Reconciled_Then_NoActiveEstablishmentEvenIfOneWasStored', () => {
    sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, 'est-old');
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile([]);

    expect(service.establishmentId()).toBeNull();
    expect(sessionStorage.getItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY)).toBeNull();
  });

  it('Given_OneMembership_When_Reconciled_Then_ItIsChosenAutomatically', () => {
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile(['est-1']);

    expect(service.establishmentId()).toBe('est-1');
  });

  it('Given_OneMembershipAndAnotherStored_When_Reconciled_Then_TheOnlyMembershipReplacesIt', () => {
    sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, 'est-old');
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile(['est-1']);

    expect(service.establishmentId()).toBe('est-1');
  });

  it('Given_SeveralMembershipsAndAStoredMember_When_Reconciled_Then_TheChoiceIsKept', () => {
    sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, 'est-2');
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile(['est-1', 'est-2']);

    expect(service.establishmentId()).toBe('est-2');
  });

  it('Given_SeveralMembershipsAndAStoredNonMember_When_Reconciled_Then_TheChoiceIsCleared', () => {
    sessionStorage.setItem(ACTIVE_ESTABLISHMENT_STORAGE_KEY, 'est-old');
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile(['est-1', 'est-2']);

    expect(service.establishmentId()).toBeNull();
  });

  it('Given_SeveralMembershipsAndNothingStored_When_Reconciled_Then_NothingIsChosen', () => {
    const service = TestBed.inject(ActiveEstablishmentService);

    service.reconcile(['est-1', 'est-2']);

    expect(service.establishmentId()).toBeNull();
  });
});
