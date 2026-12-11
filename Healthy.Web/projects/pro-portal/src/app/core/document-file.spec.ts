import { checkDocumentFile, MAX_DOCUMENT_BYTES } from './document-file';

describe('checkDocumentFile (D5)', () => {
  it.each(['application/pdf', 'image/jpeg', 'image/png'])('Given_%s_When_Checked_Then_Accepted', (type) => {
    expect(checkDocumentFile({ type, size: 1024 })).toBeNull();
  });

  it('Given_AnExecutable_When_Checked_Then_RefusedAsWrongType', () => {
    expect(checkDocumentFile({ type: 'application/x-msdownload', size: 10 })).toBe('type');
    expect(checkDocumentFile({ type: '', size: 10 })).toBe('type');
  });

  it('Given_TenMegabytes_When_Checked_Then_AcceptedButOneByteMoreIsRefused', () => {
    expect(checkDocumentFile({ type: 'application/pdf', size: MAX_DOCUMENT_BYTES })).toBeNull();
    expect(checkDocumentFile({ type: 'application/pdf', size: MAX_DOCUMENT_BYTES + 1 })).toBe('size');
  });
});
