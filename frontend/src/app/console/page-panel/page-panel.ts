import { Component, input, output } from '@angular/core';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { CONTROL_KINDS, MAX_LABEL, MAX_PAGES } from '../console';
import type { ConsolePage } from '../console';

/**
 * The panel at the right of the Console view while it is laid out and no control is chosen: the
 * page shown (its name, its place among the pages, taking it away), a new page, and the kinds of
 * controls to add to the page. A control comes to the first place with room; a drag takes it where
 * it belongs.
 */
@Component({
  host: { role: 'complementary', 'aria-label': 'The page and new controls' },
  imports: [LampButton],
  selector: 'lm-page-panel',
  styleUrl: './page-panel.css',
  templateUrl: './page-panel.html',
})
export class PagePanel {
  /** The page shown; null while the console has none. */
  readonly page = input<ConsolePage | null>(null);
  /** Its place among the pages, from 0. */
  readonly index = input(0);
  readonly pages = input(0);
  /** What the last try to add a control said, when there was no room for it. */
  readonly message = input('');
  readonly renamed = output<string>();
  readonly moved = output<-1 | 1>();
  readonly removed = output<void>();
  readonly pageAdded = output<void>();
  readonly added = output<number>();

  protected readonly kinds = CONTROL_KINDS;
  protected readonly maxLabel = MAX_LABEL;
  protected readonly maxPages = MAX_PAGES;

  protected onName(event: Event): void {
    this.renamed.emit((event.target as HTMLInputElement).value.slice(0, MAX_LABEL));
  }
}
