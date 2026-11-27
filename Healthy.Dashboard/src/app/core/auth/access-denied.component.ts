import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';

@Component({
  selector: 'app-access-denied',
  imports: [RouterLink, MatButtonModule, MatIconModule, TranslocoPipe],
  templateUrl: './access-denied.component.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './access-denied.component.scss',
})
export class AccessDeniedComponent {
  private readonly route = inject(ActivatedRoute);

  /** Policy name from query (e.g. RequireReceptionistOrAbove). */
  readonly policy = this.route.snapshot.queryParamMap.get('policy');
}
