import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { provideTestTransloco } from '@healthy/shared/i18n';
import { AppComponent } from './app.component';

describe('AppComponent', () => {
  it('Given_TheApplication_When_Created_Then_ItHostsTheRouterOutlet', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideTestTransloco({ en: {} })] });
    const fixture = TestBed.createComponent(AppComponent);
    await fixture.whenStable();

    expect(fixture.componentInstance).toBeTruthy();
    expect((fixture.nativeElement as HTMLElement).querySelector('router-outlet')).not.toBeNull();
  });
});
