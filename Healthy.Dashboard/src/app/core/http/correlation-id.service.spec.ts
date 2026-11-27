import { TestBed } from '@angular/core/testing';

import { CorrelationIdService } from './correlation-id.service';

describe('CorrelationIdService', () => {
  it('Given_Service_When_GetIdTwice_Then_ReturnsSameNonEmptyId', () => {
    const service = TestBed.inject(CorrelationIdService);

    const first = service.getId();

    expect(first.length).toBeGreaterThan(0);
    expect(service.getId()).toBe(first);
  });

  it('Given_SecureContext_When_GetId_Then_IdLooksLikeUuid', () => {
    const id = TestBed.inject(CorrelationIdService).getId();

    // `crypto.randomUUID` (UUID v4) ou, à défaut, le repli `<horodatage>-<aléatoire>`.
    expect(id).toMatch(/^([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|\d+-[0-9a-z]*)$/);
  });

  it('Given_TwoInjectors_When_GetId_Then_IdsDiffer', () => {
    const first = TestBed.inject(CorrelationIdService).getId();
    TestBed.resetTestingModule();

    const second = TestBed.inject(CorrelationIdService).getId();

    expect(second).not.toBe(first);
  });
});
