import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { swatchOf, typeOf } from '../../fixtures/fixtures';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { ConsoleControl, consoleKey } from '../console';

/** A row of a matrix as it shows: the name of its lights, the color they shine in now, and its keys. */
interface Row {
  readonly name: string;
  readonly shining: string | null;
  readonly cells: readonly {
    readonly name: string;
    readonly color: string;
    readonly key: string;
    readonly level: 1 | 2 | 3;
  }[];
}

/**
 * A matrix of the console: a row for each group of lights (or light), a key for each color. A key
 * gives the lights of its row its color (a dark light comes up to full with it; a moving head with a
 * color wheel turns it to the nearest slot), so each row shows one color at a time; a key is lit while
 * its row shines in its color, and pressed then it takes the row down. The keys are named for a
 * shortcut and MIDI as "console.12.2.3" (row 2, color 3).
 */
@Component({
  host: { class: 'console-control', '[style.--columns]': 'control().colors.length + 1' },
  imports: [LampButton],
  selector: 'lm-console-matrix',
  styleUrl: './console-matrix.css',
  templateUrl: './console-matrix.html',
})
export class ConsoleMatrix {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);

  protected readonly rows = computed<readonly Row[]>(() => {
    const control = this.control();
    const shown = this.store.shownChannels();
    const plan = this.store.stage();
    return control.targets.map((target, row) => {
      // the color of the first of its lights that shines: its mix, or the slot of its color wheel
      const light = this.store
        .consoleLights(target)
        .find((item) => this.store.fixtureIntensity(item) > 0);
      return {
        name: this.store.consoleTargetName(target),
        shining: light ? swatchOf(light, typeOf(plan, light), shown) : null,
        cells: control.colors.map((swatch, column) => ({
          name: swatch.name,
          color: swatch.color,
          key: consoleKey(control.id, row + 1, column + 1),
          level: this.store.consoleCellLamp(control, row, column),
        })),
      };
    });
  });

  protected press(row: number, column: number): void {
    if (!this.editing()) this.store.pressConsoleCell(this.control(), row, column);
  }
}
