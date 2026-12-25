import { TestBed } from '@angular/core/testing';

import { problem } from '../testing/problem';
import { IntentKeys } from './intent-keys';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('IntentKeys (Idempotency-Key par intention)', () => {
  const keys = (): IntentKeys => TestBed.inject(IntentKeys);
  const intent = { slotId: 's1', start: '2026-12-30T09:30:00Z' };

  afterEach(() => sessionStorage.clear());

  it('Given_AnIntent_When_AskedTwice_Then_TheSameUuidIsReturned_EvenAfterAReload', () => {
    const first = keys().keyFor('book', intent);
    TestBed.resetTestingModule();

    expect(first).toMatch(UUID);
    expect(keys().keyFor('book', { ...intent })).toBe(first);
  });

  it('Given_AChangedChoice_When_Asked_Then_ANewKeyIsReturned', () => {
    const first = keys().keyFor('book', intent);

    expect(keys().keyFor('book', { ...intent, slotId: 's2' })).not.toBe(first);
  });

  it.each([
    ['a network cut', problem(0, '')],
    ['a server failure', problem(503, 'gateway.upstream_unavailable')],
    ['a request still in progress', problem(409, 'idempotency.in_progress')],
    ['an unexpected error', new Error('boom')],
    ['an expired session, which says nothing of the first request', problem(401, 'auth.unauthenticated')],
    ['a rate limit, which says nothing of the first request', problem(429, '')],
  ])('Given_AnUnknownOutcome_When_Settled_Then_TheKeyIsKeptForARetry (%s)', (_label, error) => {
    const first = keys().keyFor('book', intent);

    keys().settle('book', error);

    expect(keys().keyFor('book', intent)).toBe(first);
  });

  it('Given_ASuccess_When_Settled_Then_TheKeyIsRenewed', () => {
    const first = keys().keyFor('book', intent);

    keys().settle('book');

    expect(keys().keyFor('book', intent)).not.toBe(first);
  });

  it('Given_AFinalRefusal_When_Settled_Then_TheKeyIsRenewedBecauseTheServerReplaysIt', () => {
    const first = keys().keyFor('book', intent);

    keys().settle('book', problem(409, 'appointment.too_many_upcoming'));

    expect(keys().keyFor('book', intent)).not.toBe(first);
  });

  it('Given_AnUnreadableStore_When_Asked_Then_AKeyIsStillReturned', () => {
    sessionStorage.setItem('hy.patient.intent.book', '{not json');

    expect(keys().keyFor('book', intent)).toMatch(UUID);
  });
});
