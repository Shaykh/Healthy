import { formatXof, paymentSeverity, refundSeverity } from './payment-format';

describe('payment format', () => {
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
    ['succeeded', 'success'],
    ['failed', 'danger'],
  ] as const)('Given_ARefundStatus_When_Presented_Then_ItsSeverity (%s)', (status, severity) => {
    expect(refundSeverity(status)).toBe(severity);
  });

  it('Given_AnAmount_When_Formatted_Then_WholeFrancs', () => {
    expect(formatXof(15000, 'en')).toBe('15,000\u00a0FCFA');
  });
});
