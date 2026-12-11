import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { AuthService, EstablishmentMembership } from '@healthy/shared/auth';
import { GATEWAY_CONFIG } from '@healthy/shared/http';
import { provideTestTransloco } from '@healthy/shared/i18n';

import { ActiveEstablishmentService } from './active-establishment.service';
import { EstablishmentSelectorComponent } from './establishment-selector.component';
import { EstablishmentNamesService } from './establishment-names.service';
import { ESTABLISHMENT_HEADER, establishmentInterceptor } from './establishment.interceptor';

const EN = {
  establishmentSelector: { label: 'Establishment', placeholder: 'Choose an establishment', single: 'Establishment: {{name}}' },
  membership: { roles: { practitioner: 'Practitioner', secretary: 'Secretary', reception: 'Reception' } },
};

const A = '11111111-1111-4111-8111-111111111111';
const B = '22222222-2222-4222-8222-222222222222';

describe('EstablishmentSelectorComponent (CT-11-008)', () => {
  const memberships = signal<EstablishmentMembership[]>([]);
  let fixture: ComponentFixture<EstablishmentSelectorComponent>;
  let active: ActiveEstablishmentService;
  const names: Record<string, string> = {};
  const load = vi.fn(() => Promise.resolve());

  const create = async (items: EstablishmentMembership[]): Promise<HTMLElement> => {
    sessionStorage.clear();
    load.mockClear();
    memberships.set(items);
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: EN }),
        { provide: AuthService, useValue: { establishments: memberships } },
        { provide: EstablishmentNamesService, useValue: { load, nameOf: (id: string) => names[id] ?? id } },
        { provide: GATEWAY_CONFIG, useValue: { gatewayUrl: 'http://gw' } },
        provideHttpClient(withInterceptors([establishmentInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    active = TestBed.inject(ActiveEstablishmentService);
    fixture = TestBed.createComponent(EstablishmentSelectorComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => sessionStorage.clear());

  it('Given_ANameFromTheApi_When_Rendered_Then_TheNameReplacesTheIdentifier', async () => {
    names[A] = 'Clinique du Plateau';
    const el = await create([
      { id: A, roles: ['establishment_admin'] },
      { id: B, roles: [] },
    ]);

    expect(load).toHaveBeenCalled();
    expect(el.querySelectorAll('select option')[1].textContent).toContain('Clinique du Plateau');
    expect(el.querySelectorAll('select option')[2].textContent).toContain(B);
    delete names[A];
  });

  it('Given_OneMembershipWithAName_When_Rendered_Then_TheNameIsShown', async () => {
    names[A] = 'Cabinet Kouassi';
    const el = await create([{ id: A, roles: [] }]);

    expect(el.querySelector('.establishment-selector__single')?.textContent).toContain('Cabinet Kouassi');
    delete names[A];
  });

  it('Given_NoMembership_When_Rendered_Then_NothingIsDisplayed', async () => {
    const el = await create([]);

    expect(load).not.toHaveBeenCalled();
    expect(el.querySelector('select')).toBeNull();
    expect(el.querySelector('.establishment-selector__single')).toBeNull();
    expect(el.textContent?.trim()).toBe('');
  });

  it('Given_OneMembership_When_Rendered_Then_ItIsShownWithoutChoice', async () => {
    const el = await create([{ id: A, roles: ['practitioner'] }]);

    expect(el.querySelector('select')).toBeNull();
    expect(el.querySelector('.establishment-selector__single')?.textContent).toContain(A);
  });

  it('Given_SeveralMemberships_When_Rendered_Then_EachEstablishmentOfTheClaimIsListed', async () => {
    const el = await create([
      { id: A, roles: ['practitioner'] },
      { id: B, roles: ['secretary', 'reception'] },
    ]);

    const options = Array.from(el.querySelectorAll('select option')).map((o) => (o as HTMLOptionElement).value);
    expect(options).toEqual(['', A, B]);
    // Recette it. 12 (RCT-12-13) : rôles traduits (le test attendait auparavant les codes bruts « secretary, reception »).
    expect(el.querySelectorAll('select option')[2].textContent?.replace(/\s+/g, ' ')).toContain('(Secretary, Reception)');
    expect(el.querySelectorAll('select option')[1].textContent?.replace(/\s+/g, ' ')).toContain('(Practitioner)');
  });

  it('Given_ActiveEstablishment_When_Rendered_Then_ItIsSelected', async () => {
    const el = await create([
      { id: A, roles: [] },
      { id: B, roles: [] },
    ]);
    active.set(B);
    fixture.detectChanges();
    await fixture.whenStable();

    expect((el.querySelector('select') as HTMLSelectElement).value).toBe(B);
  });

  it('Given_SeveralMemberships_When_AnotherIsChosen_Then_TheActiveEstablishmentAndTheTransmittedHeaderChange', async () => {
    const el = await create([
      { id: A, roles: ['practitioner'] },
      { id: B, roles: ['secretary'] },
    ]);
    const http = TestBed.inject(HttpClient);
    const controller = TestBed.inject(HttpTestingController);
    const select = el.querySelector('select') as HTMLSelectElement;

    select.value = A;
    select.dispatchEvent(new Event('change'));
    http.get('http://gw/api/v1/ping').subscribe();
    const first = controller.expectOne('http://gw/api/v1/ping');
    expect(first.request.headers.get(ESTABLISHMENT_HEADER)).toBe(A);
    first.flush({});

    select.value = B;
    select.dispatchEvent(new Event('change'));
    http.get('http://gw/api/v1/ping').subscribe();
    const second = controller.expectOne('http://gw/api/v1/ping');
    expect(second.request.headers.get(ESTABLISHMENT_HEADER)).toBe(B);
    second.flush({});
    expect(active.establishmentId()).toBe(B);
  });

  it('Given_TheEmptyChoice_When_Selected_Then_NoEstablishmentIsActive', async () => {
    const el = await create([
      { id: A, roles: [] },
      { id: B, roles: [] },
    ]);
    active.set(A);
    const select = el.querySelector('select') as HTMLSelectElement;

    select.value = '';
    select.dispatchEvent(new Event('change'));

    expect(active.establishmentId()).toBeNull();
  });
});
