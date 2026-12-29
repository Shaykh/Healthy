import { TestBed } from '@angular/core/testing';

import { Api, getPlatformPayment, listPlatformPayments, supportGetEstablishments } from '@healthy/shared/api';
import { PlatformPaymentsService } from './platform-payments.service';

describe('PlatformPaymentsService (US-069, POL-192)', () => {
  const calls: { fn: unknown; params: unknown }[] = [];
  let answer: () => unknown;
  let service: PlatformPaymentsService;

  beforeEach(() => {
    calls.length = 0;
    answer = () => ({ items: [] });
    TestBed.configureTestingModule({
      providers: [
        {
          provide: Api,
          useValue: {
            invoke: (fn: unknown, params: unknown) => {
              calls.push({ fn, params });
              return Promise.resolve().then(() => answer());
            },
          },
        },
      ],
    });
    service = TestBed.inject(PlatformPaymentsService);
  });

  it('Given_APageAndFilters_When_Listing_Then_OnlyTheFilledFiltersAreSent', async () => {
    await service.list(2, { alert: 'refund_pending_too_long' });

    expect(calls).toEqual([{ fn: listPlatformPayments, params: { page: 2, pageSize: 20, alert: 'refund_pending_too_long' } }]);
  });

  it('Given_AnId_When_Read_Then_TheDetailIsRequested', async () => {
    await service.get('pay1');

    expect(calls).toEqual([{ fn: getPlatformPayment, params: { paymentId: 'pay1' } }]);
  });

  it('Given_Establishments_When_Named_Then_EachDistinctIdIsAskedOnce', async () => {
    answer = () => [{ id: 'e1', name: 'Clinique' }];

    const names = await service.establishmentNames(['e1', 'e1']);

    expect(calls).toEqual([{ fn: supportGetEstablishments, params: { ids: ['e1'] } }]);
    expect(names).toEqual({ e1: 'Clinique' });
  });

  it('Given_NoIdOrAFailure_When_Named_Then_NoName', async () => {
    expect(await service.establishmentNames([])).toEqual({});
    expect(calls).toEqual([]);
    answer = () => {
      throw new Error('down');
    };
    expect(await service.establishmentNames(['e1'])).toEqual({});
  });
});
