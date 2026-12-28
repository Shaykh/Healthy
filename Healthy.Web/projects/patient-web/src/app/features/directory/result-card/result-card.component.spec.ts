import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { DirectoryEntry } from '@healthy/shared/api';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { ScreenHarness } from '../../../testing/screen-harness';
import { EN } from '../../../testing/translations';
import { DirectoryReferentials } from '../directory-referentials';
import { ResultCardComponent } from './result-card.component';

@Component({ imports: [ResultCardComponent], template: `<hy-result-card [entry]="entry" />` })
class HostComponent {
  entry: DirectoryEntry = {};
}

describe('ResultCardComponent (RG-025, RG-026, D9)', () => {
  const render = async (entry: DirectoryEntry): Promise<ScreenHarness> => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: EN })] });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    TestBed.inject(DirectoryReferentials).specialties.set([{ code: 'pediatrics', label: 'Pediatrics' }]);
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.entry = entry;
    const screen = new ScreenHarness(fixture);
    await screen.settle();
    return screen;
  };

  it('Given_AnEstablishmentWithoutOptionalFields_When_Rendered_Then_OnlyTheNameKindAndLinkAreShown', async () => {
    const screen = await render({ id: 'e-1', kind: 'establishment', displayName: 'Clinique' });

    expect(screen.text('.result-card__kind')).toContain('Establishment');
    expect(screen.el.querySelector('.result-card__specialties')).toBeNull();
    expect(screen.el.querySelector('.result-card__landmark')).toBeNull();
    expect(screen.el.querySelector('.result-card__distance')).toBeNull();
    expect(screen.el.querySelector('.result-card__fee')).toBeNull();
    expect(screen.el.querySelector('.result-card__verified')).toBeNull();
    expect(screen.el.querySelector('a.result-card__link')?.getAttribute('href')).toBe('/directory/establishments/e-1');
  });

  it('Given_AProfessionalWithFeeZero_When_Rendered_Then_TheFeeIsStillShown', async () => {
    const screen = await render({ id: 'p-1', kind: 'professional', displayName: 'Dr X', feeMinXof: 0, specialties: ['pediatrics'] });

    expect(screen.text('.result-card__fee')).toContain('From 0\u00a0FCFA');
    expect(screen.text('.result-card__specialties')).toContain('Pediatrics');
  });

  it.each([
    [640, '640 m away'],
    [999.6, '1000 m away'],
    [1000, '1 km away'],
    [12340, '12.3 km away'],
  ])('Given_ADistanceOf_%s_Meters_When_Rendered_Then_%s', async (meters, expected) => {
    const screen = await render({ id: 'p-1', kind: 'professional', displayName: 'Dr X', distanceMeters: meters });

    expect(screen.text('.result-card__distance').trim()).toBe(expected);
  });
});
