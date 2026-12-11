import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

import { EmptyStateComponent, PageHeaderComponent, SectionCardComponent } from '@healthy/shared/ui';

/** Page affichée pour toute route inconnue (`**`). */
@Component({
  selector: 'hy-not-found',
  imports: [RouterLink, MatButtonModule, TranslocoPipe, EmptyStateComponent, PageHeaderComponent, SectionCardComponent],
  templateUrl: './not-found.component.html',
  styleUrl: './not-found.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFoundComponent {}
