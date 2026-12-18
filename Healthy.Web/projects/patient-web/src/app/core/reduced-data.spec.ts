import { TestBed } from '@angular/core/testing';

import { REDUCED_DATA_KEY, ReducedData } from './reduced-data';

describe('ReducedData', () => {
  afterEach(() => {
    localStorage.removeItem(REDUCED_DATA_KEY);
    vi.unstubAllGlobals();
  });

  it('Given_NoChoiceAndNoDataSaver_When_Created_Then_ItIsOff', () => {
    expect(TestBed.inject(ReducedData).enabled()).toBe(false);
  });

  it('Given_TheBrowserDataSaver_When_Created_Then_ItIsOn', () => {
    vi.stubGlobal('navigator', { ...navigator, connection: { saveData: true } });

    expect(TestBed.inject(ReducedData).enabled()).toBe(true);
  });

  it('Given_AStoredChoice_When_Created_Then_ItOverridesTheDataSaver', () => {
    vi.stubGlobal('navigator', { ...navigator, connection: { saveData: true } });
    localStorage.setItem(REDUCED_DATA_KEY, 'false');

    expect(TestBed.inject(ReducedData).enabled()).toBe(false);
  });

  it('Given_AChoice_When_Set_Then_ItIsKeptAndRestored', () => {
    TestBed.inject(ReducedData).set(true);

    expect(localStorage.getItem(REDUCED_DATA_KEY)).toBe('true');
    TestBed.resetTestingModule();
    expect(TestBed.inject(ReducedData).enabled()).toBe(true);
  });
});
