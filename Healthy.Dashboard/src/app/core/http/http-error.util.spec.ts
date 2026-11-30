import { HttpErrorResponse } from '@angular/common/http';

import { httpErrorDetail } from './http-error.util';

const httpError = (init: { status: number; error?: unknown; statusText?: string }): HttpErrorResponse =>
  new HttpErrorResponse({ url: '/api/v1/Patients', ...init });

describe('httpErrorDetail', () => {
  it('Given_ProblemJsonWithDetail_When_Formatted_Then_ReturnsDetail', () => {
    const err = httpError({ status: 400, error: { title: 'Bad Request', detail: 'Email is invalid.' } });

    expect(httpErrorDetail(err)).toBe('Email is invalid.');
  });

  it('Given_ProblemJsonWithTitleOnly_When_Formatted_Then_ReturnsTitle', () => {
    const err = httpError({ status: 404, error: { title: 'Not Found' } });

    expect(httpErrorDetail(err)).toBe('Not Found');
  });

  it('Given_ProblemJsonWithValidationErrors_When_Formatted_Then_ReturnsTitleNotFieldMessages', () => {
    // Comportement actuel : le dictionnaire `errors` (validation) n'est pas détaillé, seul le titre est repris.
    const err = httpError({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { FirstName: ['First name is required.'] },
      },
    });

    expect(httpErrorDetail(err)).toBe('One or more validation errors occurred.');
  });

  it('Given_NetworkError_When_Formatted_Then_ReturnsNetworkMessage', () => {
    const err = httpError({ status: 0, error: new ProgressEvent('error') });

    expect(httpErrorDetail(err)).toBe('Network error — check Gateway URL and CORS.');
  });

  it('Given_Unauthorized_When_Formatted_Then_ReturnsSignInMessage', () => {
    const err = httpError({ status: 401, error: null });

    expect(httpErrorDetail(err)).toContain('Unauthorized');
  });

  it('Given_ServerErrorWithoutBody_When_Formatted_Then_ReturnsHttpErrorMessage', () => {
    const err = httpError({ status: 500, error: null, statusText: 'Internal Server Error' });

    expect(httpErrorDetail(err)).toBe(err.message);
    expect(httpErrorDetail(err)).toContain('500');
  });

  it('Given_PlainTextBody_When_Formatted_Then_FallsBackToHttpErrorMessage', () => {
    const err = httpError({ status: 502, error: 'upstream down' });

    expect(httpErrorDetail(err)).toBe(err.message);
  });

  it('Given_NonHttpError_When_Formatted_Then_ReturnsGenericMessage', () => {
    expect(httpErrorDetail(new Error('boom'))).toBe('An unexpected error occurred.');
    expect(httpErrorDetail(undefined)).toBe('An unexpected error occurred.');
  });
});
