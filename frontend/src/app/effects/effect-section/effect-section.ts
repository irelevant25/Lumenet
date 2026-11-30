import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { stripNumbers } from '../../desk/desk-types';
import { effectLamp } from '../effects';
import { heldItem, itemBlinks, itemWaits } from '../../desk/function-mode';
import { LampLevel } from '../../desk/lamps';
import { DragScroll } from '../../shared/drag-scroll';
import { PressedInSight } from '../../shared/pressed-in-sight';
import { MeasuredWidth } from '../../shared/measured-width';
import { FaderStrip } from '../../shared/fader-strip/fader-strip';
import { LampButton } from '../../shared/lamp-button/lamp-button';

/**
 * Rows of effect faders, with the keys that choose which effects they show: on the main view (as many
 * rows as Settings says, each as long as a row of memories), and one row at the top of the Effects
 * view. Each effect has its fader (raised from zero it starts the effect, at zero it stops it), its
 * key under it (moves the fader up in the effect's fade-in time and down in its fade-out time), and
 * its name under the key. On the Effects view the name chooses the effect the editor works on, as the
 * key of an empty number does, and the row has as many faders as the window has room for.
 */
@Component({
  imports: [DragScroll, FaderStrip, LampButton, PressedInSight, MeasuredWidth],
  selector: 'lm-effect-section',
  // the same layout as the row of memories
  styleUrl: '../../main/memory-section/memory-section.css',
  templateUrl: './effect-section.html',
})
export class EffectSection {
  protected readonly store = inject(DeskStore);

  /** True on the Effects view: the names choose the effect to edit. */
  readonly choosing = input(false);

  private readonly perPage = computed(() =>
    this.choosing() ? this.store.viewStripsPerPage() : this.store.effectsPerPage(),
  );
  private readonly perRow = computed(() =>
    this.choosing() ? this.store.viewStripsPerPage() : this.store.stripsPerRow(),
  );
  /** The first effect of the page that is shown. */
  protected readonly first = computed(() =>
    this.choosing() ? this.store.viewFirstEffect() : this.store.firstEffect(),
  );

  /** The effects of the page that is shown, row by row. */
  protected readonly rows = computed(() => {
    const perRow = this.perRow();
    const shown = this.store.shownEffects();
    return Array.from({ length: this.perPage() / perRow }, (_, row) =>
      stripNumbers(this.first() + row * perRow, perRow).filter((number) => number <= shown),
    );
  });

  /** The page keys: full for the page that is shown, half for a page with an effect on it. */
  protected readonly pages = computed(() => {
    const perPage = this.perPage();
    const shown = this.first();
    const effects = this.store.effectsByNumber();
    const count = this.store.shownEffects();
    return Array.from({ length: Math.ceil(count / perPage) }, (_, page) => {
      const first = page * perPage + 1;
      const last = Math.min(count, first + perPage - 1);
      const holds = stripNumbers(first, last - first + 1).some((number) => effects.has(number));
      const lamp: LampLevel = first === shown ? 3 : holds ? 2 : 1;
      return { first, last, shown: first === shown, lamp };
    });
  });

  /**
   * The key of an effect moves its fader (see DeskStore.toggleEffect), or Copy or Del works on it
   * (DeskStore.pressItem). On the Effects view the key of an empty number chooses it instead (unless
   * Copy waits for the number to copy to), and the view offers the kinds to make it; a copy made
   * there is chosen.
   */
  protected press(number: number): void {
    const mode = this.store.mode();
    if (this.choosing() && !this.store.effectsByNumber().has(number) && !itemWaits(mode)) {
      this.store.chosenEffect.set(number);
      return;
    }
    const copying = mode.kind === 'copy-target' && mode.of === 'effect' && mode.from !== number;
    this.store.pressItem('effect', number);
    if (this.choosing() && copying) this.store.chosenEffect.set(number);
  }

  protected levelOf(number: number): number {
    return this.store.effectPlaybacks().get(number)?.level ?? 0;
  }

  /** The effect Copy copies from stays lit. */
  protected lamp(number: number): LampLevel {
    if (heldItem(this.store.mode(), 'effect') === number) return 3;
    return effectLamp(
      this.store.effectsByNumber().get(number),
      this.store.effectPlaybacks().get(number),
    );
  }

  /** While its key moves its fader, and while Copy or Del waits for it. */
  protected blinks(number: number): boolean {
    return (
      (this.store.effectPlaybacks().get(number)?.fading ?? false) ||
      itemBlinks(this.store.mode(), 'effect', number, this.store.effectsByNumber().has(number))
    );
  }

  protected nameOf(number: number): string {
    return this.store.effectsByNumber().get(number)?.name ?? '';
  }
}
