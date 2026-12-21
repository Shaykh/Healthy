import { DEFAULT_FILTERS, parseFilters, toApiParams, toQueryParams } from './directory-query';

describe('directory-query', () => {
  it('Given_NoParameters_When_Parsed_Then_TheDefaultsOfTheContractApply', () => {
    const filters = parseFilters({});

    expect(filters).toEqual({
      q: '', specialty: '', commune: '', neighbourhood: '', lat: null, lon: null, radiusKm: 5, maxFeeXof: null,
      acceptsCmu: false, gender: '', mode: '', sort: 'availability', page: 1, view: 'list',
    });
    expect(DEFAULT_FILTERS).toEqual(filters);
  });

  it('Given_Parameters_When_Parsed_Then_EachFilterIsRead', () => {
    const filters = parseFilters({
      q: 'pediatre', specialty: 'pediatrics', commune: 'yopougon', neighbourhood: 'yopougon-sicogi', lat: '5.3', lon: '-4.1',
      radiusKm: '12', maxFeeXof: '15000', acceptsCmu: 'true', gender: 'female', mode: 'teleconsultation', sort: 'fee', page: '3', view: 'map',
    });

    expect(filters).toMatchObject({
      q: 'pediatre', specialty: 'pediatrics', commune: 'yopougon', neighbourhood: 'yopougon-sicogi', lat: 5.3, lon: -4.1,
      radiusKm: 12, maxFeeXof: 15000, acceptsCmu: true, gender: 'female', mode: 'teleconsultation', sort: 'fee', page: 3, view: 'map',
    });
  });

  it.each([['0', 1], ['-4', 1], ['500', 50], ['abc', 5], ['7.6', 8]])(
    'Given_RadiusOutOfBounds_When_Parsed_Then_ItIsClampedToTheContractBounds (%s)',
    (radius, expected) => {
      expect(parseFilters({ radiusKm: radius }).radiusKm).toBe(expected);
    },
  );

  it('Given_InvalidValues_When_Parsed_Then_TheyFallBackToTheDefaults', () => {
    const filters = parseFilters({ gender: 'x', mode: 'y', sort: 'z', page: '0', view: 'q', lat: 'nope', maxFeeXof: '-3' });

    expect(filters).toMatchObject({ gender: '', mode: '', sort: 'availability', page: 1, view: 'list', lat: null, lon: null, maxFeeXof: null });
  });

  it('Given_ALatitudeWithoutLongitude_When_Parsed_Then_TheWholePositionIsDropped', () => {
    expect(parseFilters({ lat: '5.3' })).toMatchObject({ lat: null, lon: null });
  });

  it('Given_DefaultFilters_When_ConvertedToTheAddress_Then_NothingIsWritten', () => {
    expect(toQueryParams(DEFAULT_FILTERS)).toEqual({});
  });

  it('Given_Filters_When_ConvertedToTheAddress_Then_OnlyNonDefaultValuesAreWritten', () => {
    const query = toQueryParams({ ...DEFAULT_FILTERS, q: 'pediatre', acceptsCmu: true, lat: 5.3, lon: -4.1, radiusKm: 10, page: 2, view: 'map' });

    expect(query).toEqual({ q: 'pediatre', acceptsCmu: 'true', lat: '5.3', lon: '-4.1', radiusKm: '10', page: '2', view: 'map' });
    expect(parseFilters(query)).toMatchObject({ q: 'pediatre', acceptsCmu: true, lat: 5.3, radiusKm: 10, page: 2, view: 'map' });
  });

  it('Given_AMaximumFee_When_ConvertedToTheAddress_Then_ItIsWrittenAndReadBack', () => {
    const query = toQueryParams({ ...DEFAULT_FILTERS, maxFeeXof: 15000 });

    expect(query).toEqual({ maxFeeXof: '15000' });
    expect(parseFilters(query).maxFeeXof).toBe(15000);
  });

  it('Given_NoPosition_When_ConvertedToApiParameters_Then_RadiusIsNotSentAndTextIsTrimmed', () => {
    const params = toApiParams({ ...DEFAULT_FILTERS, q: '  pediatre ', commune: 'yopougon' }, false);

    expect(params).toEqual({ q: 'pediatre', commune: 'yopougon', page: 1, pageSize: 20, sort: 'availability' });
  });

  it('Given_APosition_When_ConvertedToApiParameters_Then_PositionAndRadiusAreSent', () => {
    const params = toApiParams({ ...DEFAULT_FILTERS, lat: 5.3, lon: -4.1, radiusKm: 8 }, false);

    expect(params).toMatchObject({ lat: 5.3, lon: -4.1, radiusKm: 8 });
  });

  it('Given_SortByDistanceWithoutPosition_When_ConvertedToApiParameters_Then_TheDefaultSortIsUsed', () => {
    const params = toApiParams({ ...DEFAULT_FILTERS, sort: 'distance' }, false);

    expect(params.sort).toBe('availability');
  });

  it('Given_ReducedData_When_ConvertedToApiParameters_Then_ASmallerFieldListIsRequested', () => {
    const full = toApiParams(DEFAULT_FILTERS, false);
    const reduced = toApiParams(DEFAULT_FILTERS, true);

    expect(full.fields).toBeUndefined();
    expect(reduced.fields).toBe('displayName,specialties,commune,neighbourhood,distanceMeters,feeMinXof,verified,acceptsCmu,siteId');
  });

  it('Given_AllFilters_When_ConvertedToApiParameters_Then_EveryFilterIsSent', () => {
    const params = toApiParams(
      { ...DEFAULT_FILTERS, specialty: 'pediatrics', neighbourhood: 'n', maxFeeXof: 15000, acceptsCmu: true, gender: 'male', mode: 'in_person', sort: 'fee', page: 2 },
      false,
    );

    expect(params).toMatchObject({ specialty: 'pediatrics', neighbourhood: 'n', maxFeeXof: 15000, acceptsCmu: true, gender: 'male', mode: 'in_person', sort: 'fee', page: 2 });
  });
});
