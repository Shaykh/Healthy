import { Component, ChangeDetectionStrategy } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Translation, TranslocoLoader, TranslocoService, provideTransloco } from '@jsverse/transloco';
import { Observable, Subject, firstValueFrom, take } from 'rxjs';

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

@Component({ template: '', changeDetection: ChangeDetectionStrategy.Eager })
class BlankPageComponent {}

/** Laisse les abonnements asynchrones de Transloco et du routeur se terminer. */
const settle = (): Promise<void> => new Promise((resolve) => setTimeout(resolve));

describe('AppBreadcrumbComponent', () => {
  let fixture: ComponentFixture<AppBreadcrumbComponent>;
  let router: Router;
  let transloco: TranslocoService;

  const setup = (): void => {
    pending.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'patients', component: BlankPageComponent },
          { path: 'patients/:id', component: BlankPageComponent },
          { path: 'staff/:id', component: BlankPageComponent },
          { path: 'access-denied', component: BlankPageComponent },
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
});
