import { formatInstant, formatXof, paymentSeverity, refundSeverity } from './platform-payment-format';

describe('platform payment format', () => {
  it.each([
    ['initiated', 'warning'],
    ['pending', 'warning'],
    ['succeeded', 'success'],
    ['failed', 'danger'],
    ['refunded', 'neutral'],
    ['unknown', 'neutral'],
  ])('Given_APaymentStatus_When_Presented_Then_ItsSeverity (%s)', (status, severity) => {
    expect(paymentSeverity(status as never)).toBe(severity);
  });

  it.each([
    ['requested', 'info'],
    ['pending', 'info'],
    ['succeeded', 'success'],
    ['failed', 'danger'],
  ] as const)('Given_ARefundStatus_When_Presented_Then_ItsSeverity (%s)', (status, severity) => {
    expect(refundSeverity(status)).toBe(severity);
  });

  it('Given_AnAmountAndAnInstant_When_Formatted_Then_WholeFrancsAndAbidjanTime', () => {
    expect(formatXof(15000, 'en')).toBe('15,000\u00a0FCFA');
    expect(formatInstant('2026-03-10T09:30:00Z', 'en')).toContain('09:30');
  });
});
