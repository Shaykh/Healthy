import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';

import { provideTestTransloco } from '../../testing/transloco-testing';
import { AccessDeniedComponent } from './access-denied.component';

const EN = {
  accessDenied: {
    title: 'Access denied',
    text: 'Your account does not have permission to open this section of the admin app.',
    requiredPolicy: 'Required policy',
    back: 'Back to dashboard',
  },
};

describe('AccessDeniedComponent', () => {
  const render = async (query: Record<string, string>): Promise<HTMLElement> => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideTestTransloco({ en: EN }),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
      ],
    });
    const fixture = TestBed.createComponent(AccessDeniedComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('Given_PolicyInQuery_When_Rendered_Then_ShowsRequiredPolicyAndBackLink', async () => {
    const el = await render({ policy: 'RequireAdmin' });

    expect(el.querySelector('h1')?.textContent).toContain('Access denied');
    expect(el.querySelector('code.access-denied__code')?.textContent).toBe('RequireAdmin');
    const back = el.querySelector('a[mat-flat-button]');
    expect(back?.getAttribute('href')).toBe('/');
    expect(back?.textContent).toContain('Back to dashboard');
  });

  it('Given_NoPolicy_When_Rendered_Then_NoPolicyLine', async () => {
    const el = await render({});

    expect(el.querySelector('.access-denied__meta')).toBeNull();
  });
});
