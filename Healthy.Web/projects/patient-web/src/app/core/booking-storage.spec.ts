import { clearBookingStorage } from './booking-storage';
import { RETURN_URL_KEY } from './registration.guard';

describe('clearBookingStorage (condition de production n° 9)', () => {
  afterEach(() => sessionStorage.clear());

  it('Given_IntentsAndAReturnAddress_When_Cleared_Then_OnlyThoseAreErased', () => {
    sessionStorage.setItem('hy.patient.intent.book', '{"fingerprint":"{}","key":"k"}');
    sessionStorage.setItem('hy.patient.intent.waitlist', '{}');
    sessionStorage.setItem(RETURN_URL_KEY, '/rendez-vous/reserver?actId=a-1');
    sessionStorage.setItem('hy.patient.deletionCancelledShown', '1');

    clearBookingStorage();

    expect(Object.keys(sessionStorage)).toEqual(['hy.patient.deletionCancelledShown']);
  });
});
