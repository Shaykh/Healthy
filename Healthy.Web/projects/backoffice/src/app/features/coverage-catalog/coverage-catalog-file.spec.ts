import { CATALOG_FILE_EXAMPLE, parseCatalogFile } from './coverage-catalog-file';

const VALID = {
  source: 'fictif',
  referenceDate: '2026-12-01',
  coveredServices: [{ code: 'A', label: 'Un', patientShareRate: 0.1 }],
  conventionedEstablishmentIds: ['00000000-0000-0000-0000-00000000c001'],
};

describe('parseCatalogFile', () => {
  it('Given_ValidJson_When_Parsed_Then_ReturnsCatalogAndCounts', () => {
    const result = parseCatalogFile(JSON.stringify(VALID));

    expect(result).toEqual({ ok: true, catalog: VALID, serviceCount: 1, establishmentCount: 1 });
  });

  it('Given_NotJson_When_Parsed_Then_NotJsonError', () => {
    expect(parseCatalogFile('{oops')).toEqual({ ok: false, errorKey: 'coverageCatalog.errors.notJson' });
  });

  it.each([
    ['null', 'null'],
    ['array', '[]'],
    ['missing source', JSON.stringify({ ...VALID, source: undefined })],
    ['missing date', JSON.stringify({ ...VALID, referenceDate: undefined })],
    ['services not an array', JSON.stringify({ ...VALID, coveredServices: 'x' })],
    ['establishments not an array', JSON.stringify({ ...VALID, conventionedEstablishmentIds: undefined })],
    ['service without code', JSON.stringify({ ...VALID, coveredServices: [{ label: 'x', patientShareRate: 0 }] })],
    ['service share not a number', JSON.stringify({ ...VALID, coveredServices: [{ code: 'A', label: 'x', patientShareRate: '0.1' }] })],
    ['establishment not a string', JSON.stringify({ ...VALID, conventionedEstablishmentIds: [1] })],
  ])('Given_BadShape_When_Parsed_Then_InvalidShapeError (%s)', (_name, text) => {
    expect(parseCatalogFile(text)).toEqual({ ok: false, errorKey: 'coverageCatalog.errors.invalidShape' });
  });

  it('Given_FormatExample_When_Parsed_Then_ItIsAValidCatalog', () => {
    const result = parseCatalogFile(CATALOG_FILE_EXAMPLE);

    expect(result.ok).toBe(true);
    expect(result.ok && result.serviceCount).toBeGreaterThan(0);
    expect(result.ok && result.establishmentCount).toBeGreaterThan(0);
  });
});
