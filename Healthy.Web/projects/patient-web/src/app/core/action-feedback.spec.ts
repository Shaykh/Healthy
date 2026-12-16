import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';

import { provideTestTransloco } from '@healthy/shared/i18n';
import { NotificationMessage, NotificationService } from '@healthy/shared/ui';

import { ActionFeedback, ERROR_FEEDBACK_LIFE_MS } from './action-feedback';

describe('ActionFeedback', () => {
  let shown: NotificationMessage[];
  let feedback: ActionFeedback;

  beforeEach(async () => {
    shown = [];
    TestBed.configureTestingModule({
      providers: [
        provideTestTransloco({ en: { done: 'Saved for {{name}}.' } }),
        { provide: NotificationService, useValue: { add: (message: NotificationMessage) => shown.push(message) } },
      ],
    });
    await firstValueFrom(TestBed.inject(TranslocoService).load('en'));
    feedback = TestBed.inject(ActionFeedback);
  });

  it('Given_ASuccessKey_When_Notified_Then_TheTranslatedMessageIsShownAsSuccess', () => {
    feedback.success('done', { name: 'Awa' });

    expect(shown).toEqual([{ severity: 'success', summary: 'Saved for Awa.' }]);
  });

  it('Given_AnErrorMessage_When_Notified_Then_ItIsShownLongerAsError', () => {
    feedback.error('Something failed.');

    expect(shown).toEqual([{ severity: 'error', summary: 'Something failed.', life: ERROR_FEEDBACK_LIFE_MS }]);
  });
});
