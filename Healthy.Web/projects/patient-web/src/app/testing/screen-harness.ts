import { ComponentFixture } from '@angular/core/testing';

/** Aides communes aux specs d'écrans : stabilisation de la détection de changements et saisie dans les champs. */
export class ScreenHarness {
  constructor(private readonly fixture: ComponentFixture<unknown>) {}

  get el(): HTMLElement {
    return this.fixture.nativeElement as HTMLElement;
  }

  async settle(): Promise<void> {
    for (let i = 0; i < 3; i++) {
      await this.fixture.whenStable();
      this.fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 0));
    }
  }

  async fill(selector: string, value: string, event = 'input'): Promise<void> {
    const control = this.el.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
    control.value = value;
    control.dispatchEvent(new Event(event));
    await this.settle();
  }

  async check(selector: string, checked: boolean): Promise<void> {
    const control = this.el.querySelector(selector) as HTMLInputElement;
    control.checked = checked;
    control.dispatchEvent(new Event('change'));
    await this.settle();
  }

  async submit(selector: string): Promise<void> {
    (this.el.querySelector(selector) as HTMLFormElement).dispatchEvent(new Event('submit'));
    await this.settle();
  }

  async click(selector: string): Promise<void> {
    (this.el.querySelector(selector) as HTMLElement).click();
    await this.settle();
  }

  text(selector: string): string {
    return this.el.querySelector(selector)?.textContent ?? '';
  }
}
