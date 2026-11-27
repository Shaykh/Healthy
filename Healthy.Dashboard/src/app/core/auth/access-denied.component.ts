import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { ButtonModule } from 'primeng/button';

@Component({
  selector: 'app-access-denied',
  imports: [RouterLink, ButtonModule, TranslocoPipe],
  templateUrl: './access-denied.component.html',
  styleUrl: './access-denied.component.scss',
})
export class AccessDeniedComponent {
  private readonly route = inject(ActivatedRoute);

  /** Policy name from query (e.g. RequireReceptionistOrAbove). */
  readonly policy = this.route.snapshot.queryParamMap.get('policy');
}
