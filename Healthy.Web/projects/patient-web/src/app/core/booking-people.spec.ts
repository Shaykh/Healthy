import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { getMyPatientProfile, listMyDependents } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { patientApi } from '../testing/appointments';
import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { problem } from '../testing/problem';
import { EN, T } from '../testing/translations';
import { BookingPeople } from './booking-people';

describe('BookingPeople (RG-043)', () => {
  const create = async (api: FakeApi): Promise<BookingPeople> => {
    TestBed.configureTestingModule({ providers: [provideTestTransloco({ en: EN }), provideFakeApi(api)] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    return TestBed.inject(BookingPeople);
  };

  it('Given_AnAccountWithADependent_When_Loaded_Then_MyselfIsNamedMeAndOthersByName', async () => {
    const people = await create(patientApi());

    await people.load();

    expect(people.label('me')).toBe(T.appointments.me);
    expect(people.label('child')).toBe('Aya Koné');
    expect(people.label('unknown')).toBe('');
  });

  it('Given_NoProfileYet_When_Loaded_Then_NobodyIsListedAndDependentsAreNotRead', async () => {
    const api = patientApi().on(getMyPatientProfile, () => {
      throw problem(404, 'patient.profile_not_found');
    });
    const people = await create(api);

    await people.load();

    expect(people.people()).toEqual([]);
    expect(api.paramsOf(listMyDependents)).toEqual([]);
  });
});
