import { isMobileDevice, itineraryFor, shareUrl } from './directory-links';

const URL_TEMPLATE = 'https://maps.test/dir?to={lat},{lon}';

describe('directory-links', () => {
  it('Given_ASiteWithAPositionOnMobile_When_AskingForTheRoute_Then_AGeoUriIsReturned', () => {
    const action = itineraryFor({ latitude: 5.3, longitude: -4.1, name: 'Cabinet A' }, { mobile: true, directionsUrl: URL_TEMPLATE });

    expect(action).toEqual({ kind: 'link', url: 'geo:5.3,-4.1?q=5.3,-4.1(Cabinet%20A)' });
  });

  it('Given_ASiteWithAPositionButNoName_When_AskingForTheRouteOnMobile_Then_TheGeoUriHasNoLabel', () => {
    expect(itineraryFor({ latitude: 5.3, longitude: -4.1 }, { mobile: true, directionsUrl: URL_TEMPLATE })).toEqual({ kind: 'link', url: 'geo:5.3,-4.1?q=5.3,-4.1' });
  });

  it('Given_ASiteWithAPositionOnDesktop_When_AskingForTheRoute_Then_TheConfiguredOnlineMapLinkIsReturned', () => {
    const action = itineraryFor({ latitude: 5.3, longitude: -4.1 }, { mobile: false, directionsUrl: URL_TEMPLATE });

    expect(action).toEqual({ kind: 'link', url: 'https://maps.test/dir?to=5.3,-4.1' });
  });

  it('Given_ASiteWithoutPosition_When_AskingForTheRoute_Then_AddressAndLandmarkAreToBeCopied', () => {
    const action = itineraryFor({ addressLine: 'Rue 12', landmark: 'Près de la pharmacie' }, { mobile: true, directionsUrl: URL_TEMPLATE });

    expect(action).toEqual({ kind: 'copy', text: 'Rue 12 - Près de la pharmacie' });
  });

  it('Given_ASiteWithOnlyALandmark_When_AskingForTheRoute_Then_OnlyTheLandmarkIsCopied', () => {
    expect(itineraryFor({ landmark: 'Carrefour' }, { mobile: false, directionsUrl: URL_TEMPLATE })).toEqual({ kind: 'copy', text: 'Carrefour' });
  });

  it('Given_ABaseUrlWithTrailingSlash_When_BuildingTheShareLink_Then_ThePublicRecordAddressIsReturned', () => {
    expect(shareUrl('https://patient.test/', 'professional', 'p-1')).toBe('https://patient.test/directory/professionals/p-1');
    expect(shareUrl('https://patient.test', 'establishment', 'e-1')).toBe('https://patient.test/directory/establishments/e-1');
  });

  it.each([
    ['Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 Mobile Safari/537.36', true],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X)', true],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120.0', false],
  ])('Given_AUserAgent_When_Classified_Then_MobileIsDetected (%s)', (agent, expected) => {
    expect(isMobileDevice(agent)).toBe(expected);
  });
});
