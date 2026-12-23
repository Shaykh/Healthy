import { HttpErrorResponse } from '@angular/common/http';

import { problemExtension } from './problem-extension';

const http = (error: unknown): HttpErrorResponse => new HttpErrorResponse({ status: 409, error });

describe('problemExtension', () => {
  it('Given_AnObjectBody_When_Read_Then_TheExtensionArrayIsReturned', () => {
    expect(problemExtension<number>(http({ conflicts: [1, 2] }), 'conflicts')).toEqual([1, 2]);
  });

  it('Given_AJsonStringBody_When_Read_Then_ItIsDecoded', () => {
    expect(problemExtension<string>(http('{"appointments":["a"]}'), 'appointments')).toEqual(['a']);
  });

  it('Given_ATextThatIsNotJson_When_Read_Then_NothingIsReturned', () => {
    expect(problemExtension(http('boom'), 'conflicts')).toEqual([]);
  });

  it('Given_AMissingOrNonArrayExtension_When_Read_Then_NothingIsReturned', () => {
    expect(problemExtension(http({ conflicts: 'x' }), 'conflicts')).toEqual([]);
    expect(problemExtension(http({}), 'conflicts')).toEqual([]);
    expect(problemExtension(http(null), 'conflicts')).toEqual([]);
  });

  it('Given_ANonHttpError_When_Read_Then_NothingIsReturned', () => {
    expect(problemExtension(new Error('x'), 'conflicts')).toEqual([]);
  });
});
