import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { TranslocoHttpLoader } from './transloco-http.loader';

describe('TranslocoHttpLoader', () => {
  it('Given_Language_When_GetTranslation_Then_GetsJsonFileOfThatLanguage', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const loader = TestBed.inject(TranslocoHttpLoader);
    const controller = TestBed.inject(HttpTestingController);
    let result: unknown;

    loader.getTranslation('fr').subscribe((t) => (result = t));

    const req = controller.expectOne('/i18n/fr.json');
    expect(req.request.method).toBe('GET');
    req.flush({ shell: { signIn: 'Se connecter' } });
    expect(result).toEqual({ shell: { signIn: 'Se connecter' } });
    controller.verify();
  });
});
