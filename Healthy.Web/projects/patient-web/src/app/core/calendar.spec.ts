import { buildIcs, downloadIcs } from './calendar';

const EVENT = {
  uid: 'a-1@seneya',
  start: '2026-12-30T09:30:00Z',
  end: '2026-12-30T10:00:00Z',
  title: 'Rendez-vous Seneya',
  description: 'Dr Awa, Kouassi',
  location: 'Cabinet; Plateau\\2\nAbidjan',
};

const unfold = (ics: string): string => ics.replace(/\r\n /g, '');

describe('calendar (.ics, US-038, D14)', () => {
  const now = new Date('2026-12-24T12:00:00.500Z');

  it('Given_AnAppointment_When_Built_Then_AWellFormedCalendarWithCrlfOnly', () => {
    const ics = buildIcs(EVENT, now);

    expect(ics.startsWith('BEGIN:VCALENDAR\r\nVERSION:2.0\r\n')).toBe(true);
    expect(ics.endsWith('END:VEVENT\r\nEND:VCALENDAR\r\n')).toBe(true);
    expect(ics.replace(/\r\n/g, '')).not.toContain('\n');
    expect(ics).toContain('\r\nUID:a-1@seneya\r\n');
    expect(ics).toContain('\r\nDTSTAMP:20261224T120000Z\r\n');
    expect(ics).toContain('\r\nDTSTART:20261230T093000Z\r\n');
    expect(ics).toContain('\r\nDTEND:20261230T100000Z\r\n');
    expect(ics).toContain('\r\nSUMMARY:Rendez-vous Seneya\r\n');
  });

  it('Given_SpecialCharacters_When_Built_Then_TheyAreEscaped', () => {
    const ics = unfold(buildIcs(EVENT, now));

    expect(ics).toContain('DESCRIPTION:Dr Awa\\, Kouassi');
    expect(ics).toContain('LOCATION:Cabinet\\; Plateau\\\\2\\nAbidjan');
  });

  it('Given_NoDescriptionNorLocation_When_Built_Then_TheyAreOmitted', () => {
    const ics = buildIcs({ uid: 'u', start: EVENT.start, end: EVENT.end, title: 't' }, now);

    expect(ics).not.toContain('DESCRIPTION');
    expect(ics).not.toContain('LOCATION');
  });

  it('Given_ALongLine_When_Built_Then_ItIsFoldedAt75Octets', () => {
    const title = 'é'.repeat(100);
    const ics = buildIcs({ ...EVENT, title }, now);

    const encoder = new TextEncoder();
    for (const line of ics.split('\r\n')) {
      expect(encoder.encode(line).length).toBeLessThanOrEqual(75);
    }
    expect(unfold(ics)).toContain(`SUMMARY:${title}`);
  });

  it('Given_AContent_When_Downloaded_Then_ACalendarFileIsOfferedAndTheUrlRevoked', () => {
    const created: Blob[] = [];
    const revoke = vi.fn();
    URL.createObjectURL = vi.fn((blob: Blob) => {
      created.push(blob);
      return 'blob:ics';
    });
    URL.revokeObjectURL = revoke;
    let downloaded = '';
    let href = '';
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      downloaded = this.download;
      href = this.href;
    });

    downloadIcs('rendez-vous.ics', 'BEGIN:VCALENDAR');

    expect(created[0].type).toBe('text/calendar;charset=utf-8');
    expect(downloaded).toBe('rendez-vous.ics');
    expect(href).toBe('blob:ics');
    expect(revoke).toHaveBeenCalledWith('blob:ics');
    click.mockRestore();
  });
});
