import { Component, ErrorHandler } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Translation, TranslocoLoader, TranslocoService, provideTransloco } from '@jsverse/transloco';
import { Observable, Subject, config, firstValueFrom, take } from 'rxjs';

import { AppBreadcrumbComponent } from './app-breadcrumb.component';
import { BreadcrumbService } from './breadcrumb.service';

const EN: Translation = {
  breadcrumb: {
    navAria: 'Breadcrumb',
    home: 'Home',
    patients: 'Patients',
    staff: 'Staff',
    accessDenied: 'Access denied',
    patientFallback: 'Patient {{id}}',
    staffFallback: 'Staff {{id}}',
    verifications: 'Verifications',
    verificationFile: 'File',
    suspensions: 'Suspensions',
    referentials: 'Referentials',
    coverage: 'CMU catalogue',
    support: 'Support',
    payments: 'Payments',
    paymentDetail: 'Details',
  },
};

const FR: Translation = {
  breadcrumb: {
    navAria: 'Fil d’Ariane',
    home: 'Accueil',
    patients: 'Patients',
    staff: 'Personnel',
    accessDenied: 'Accès refusé',
    patientFallback: 'Patient {{id}}',
    staffFallback: 'Personnel {{id}}',
    verifications: 'Vérifications',
    verificationFile: 'Dossier',
    suspensions: 'Suspensions',
    referentials: 'Référentiels',
    coverage: 'Catalogue CMU',
    support: 'Support',
  },
};

/** Livraison des traductions pilotée par le test : une langue n'est « chargée » que lorsque le test l'émet (comme une requête HTTP lente). */
const pending = new Map<string, Subject<Translation>>();

class DeferredLoader implements TranslocoLoader {
  getTranslation(lang: string): Observable<Translation> {
    const subject = pending.get(lang) ?? new Subject<Translation>();
    pending.set(lang, subject);
    return subject.pipe(take(1));
  }
}

@Component({ template: '' })
class BlankPageComponent {}

/** Laisse les abonnements asynchrones de Transloco et du routeur se terminer. */
const settle = (): Promise<void> => new Promise((resolve) => setTimeout(resolve));

describe('AppBreadcrumbComponent', () => {
  let fixture: ComponentFixture<AppBreadcrumbComponent>;
  let router: Router;
  let transloco: TranslocoService;
  /** Erreurs remontées à l'ErrorHandler pendant le rendu (aucune n'est attendue). */
  let renderErrors: unknown[];

  const setup = (): void => {
    pending.clear();
    renderErrors = [];
    TestBed.configureTestingModule({
      rethrowApplicationErrors: false,
      providers: [
        { provide: ErrorHandler, useValue: { handleError: (e: unknown) => renderErrors.push(e) } },
        provideRouter([
          { path: 'patients', component: BlankPageComponent },
          { path: 'patients/:id', component: BlankPageComponent },
          { path: 'staff/:id', component: BlankPageComponent },
          { path: 'access-denied', component: BlankPageComponent },
          { path: 'verifications', component: BlankPageComponent },
          { path: 'verifications/:kind/:id', component: BlankPageComponent },
          { path: 'suspensions', component: BlankPageComponent },
          { path: 'referentials', component: BlankPageComponent },
          { path: 'coverage', component: BlankPageComponent },
          { path: 'support', component: BlankPageComponent },
          { path: 'payments', component: BlankPageComponent },
          { path: 'payments/:id', component: BlankPageComponent },
        ]),
        provideTransloco({
          config: { availableLangs: ['en', 'fr'], defaultLang: 'en', reRenderOnLangChange: true },
          loader: DeferredLoader,
        }),
      ],
    });
    router = TestBed.inject(Router);
    transloco = TestBed.inject(TranslocoService);
    fixture = TestBed.createComponent(AppBreadcrumbComponent);
  };

  const deliver = async (lang: string, translation: Translation): Promise<void> => {
    pending.get(lang)?.next(translation);
    await settle();
    fixture.detectChanges();
  };

  const currentLabel = (): string | null | undefined =>
    (fixture.nativeElement as HTMLElement).querySelector('[aria-current="page"]')?.textContent?.trim();

  it('Given_TranslationsLoadedAfterFirstNavigation_When_Loaded_Then_CurrentLabelIsTranslated', async () => {
    setup();
    await router.navigateByUrl('/patients');
    fixture.detectChanges();
    await settle();
    // Direct load of a deep page: the navigation ended before the translation file arrived.
    expect(transloco.translate('breadcrumb.patients')).toBe('breadcrumb.patients');

    await deliver('en', EN);

    expect(currentLabel()).toBe('Patients');
  });

  it('Given_TranslationsLoadedAfterFirstNavigation_When_AccessDenied_Then_LabelIsTranslated', async () => {
    setup();
    await router.navigateByUrl('/access-denied?policy=RequireAdmin');
    fixture.detectChanges();

    await deliver('en', EN);

    expect(currentLabel()).toBe('Access denied');
  });

  it.each([
    ['/verifications', 'Verifications'],
    ['/verifications/professional/p1', 'File'],
    ['/suspensions', 'Suspensions'],
    ['/referentials', 'Referentials'],
    ['/coverage', 'CMU catalogue'],
    ['/support', 'Support'],
    ['/payments', 'Payments'],
    ['/payments/p1', 'Details'],
  ])('Given_PlatformRoute_When_Navigated_Then_CurrentLabelIsTranslated (%s)', async (url, label) => {
    setup();
    await router.navigateByUrl(url);
    fixture.detectChanges();

    await deliver('en', EN);

    expect(currentLabel()).toBe(label);
  });

  it('Given_TranslationsLoadedAfterFirstNavigation_When_DetailFallback_Then_InterpolatedLabelIsTranslated', async () => {
    setup();
    await router.navigateByUrl('/staff/42');
    fixture.detectChanges();

    await deliver('en', EN);

    expect(currentLabel()).toBe('Staff 42');
  });

  it('Given_TranslationsAlreadyLoaded_When_Navigating_Then_LabelsAreTranslated', async () => {
    setup();
    fixture.detectChanges();
    await deliver('en', EN);

    await router.navigateByUrl('/patients/7');
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Patients');
    expect(currentLabel()).toBe('Patient 7');
  });

  it('Given_DetailLabel_When_Set_Then_ReplacesTheFallback', async () => {
    setup();
    fixture.detectChanges();
    await deliver('en', EN);
    await router.navigateByUrl('/patients/7');
    fixture.detectChanges();

    TestBed.inject(BreadcrumbService).setDetailLabel('Jane Doe');
    fixture.detectChanges();

    expect(currentLabel()).toBe('Jane Doe');
  });

  it('Given_LabelsDisplayed_When_SwitchingToFrench_Then_LabelsFollowAfterLoad', async () => {
    setup();
    await router.navigateByUrl('/staff/42');
    fixture.detectChanges();
    await deliver('en', EN);
    expect(currentLabel()).toBe('Staff 42');

    transloco.setActiveLang('fr');
    await deliver('fr', FR);
    await firstValueFrom(transloco.load('fr'));
    fixture.detectChanges();

    expect(currentLabel()).toBe('Personnel 42');
  });

  it('Given_FrenchLoadFails_When_LanguageSwitches_Then_RenderDoesNotThrowAndBreadcrumbSurvives', async () => {
    // Le pipe `transloco` de la bibliothèque (gabarit) s'abonne lui-même à la langue sans gestionnaire d'erreur : son
    // erreur non gérée est interceptée ici pour que le test ne porte que sur le fil d'Ariane (signal `langTick`).
    // Le chargeur factice de ce spec échoue volontairement ; le chargeur de l'application, lui, absorbe l'échec
    // (REV-07-018, voir `transloco-app.config.spec.ts`) : la neutralisation reste donc nécessaire ici.
    config.onUnhandledError = () => undefined;
    try {
      setup();
      await router.navigateByUrl('/patients');
      fixture.detectChanges();
      await deliver('en', EN);

      transloco.setActiveLang('fr');
      pending.get('fr')?.error(new Error('Failed to load fr'));
      await settle();

      fixture.detectChanges();
      transloco.setActiveLang('en');
      await settle();
      fixture.detectChanges();
      await settle();

      expect(renderErrors).toEqual([]);
      expect(currentLabel()).toBe('Patients');
    } finally {
      config.onUnhandledError = null;
    }
  });
});
