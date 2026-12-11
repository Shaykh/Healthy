import { statusSeverity } from './status-severity';

describe('statusSeverity', () => {
  it.each([
    ['verified', 'success'],
    ['published', 'success'],
    ['active', 'success'],
    ['pending_verification', 'info'],
    ['pending', 'info'],
    ['invited', 'info'],
    ['draft', 'neutral'],
    ['rejected', 'danger'],
    ['suspended', 'danger'],
    ['revoked', 'neutral'],
    ['expired', 'neutral'],
    ['something_else', 'neutral'],
    ['', 'neutral'],
  ])('Given_Status_When_Mapped_Then_Severity (%s -> %s)', (status, expected) => {
    expect(statusSeverity(status)).toBe(expected);
  });
});
