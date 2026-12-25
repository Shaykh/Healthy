import { HttpErrorResponse } from '@angular/common/http';

import { problemCode, problemExtension } from './problem.util';

const problem = (error: unknown): HttpErrorResponse => new HttpErrorResponse({ status: 409, error });

describe('problem.util', () => {
  it('Given_AProblemWithACodeAndExtension_When_Read_Then_BothAreReturned', () => {
    const err = problem({ code: 'appointment.slot_unavailable', alternatives: [{ id: 's' }] });

    expect(problemCode(err)).toBe('appointment.slot_unavailable');
    expect(problemExtension(err, 'alternatives')).toEqual([{ id: 's' }]);
  });

  it('Given_ATextBody_When_Read_Then_ItIsDecoded', () => {
    const err = problem(JSON.stringify({ code: 'a.b', list: [1] }));

    expect(problemCode(err)).toBe('a.b');
    expect(problemExtension(err, 'list')).toEqual([1]);
  });

  it.each([
    ['not an HTTP error', new Error('x')],
    ['a text that is not JSON', problem('oops')],
    ['an empty body', problem(null)],
    ['unexpected types', problem({ code: 4, list: 'x' })],
  ])('Given_NoUsableContent_When_Read_Then_NothingIsReturned (%s)', (_label, err) => {
    expect(problemCode(err)).toBeNull();
    expect(problemExtension(err, 'list')).toEqual([]);
  });
});
