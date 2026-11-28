import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { ALL_UNITS, clockText, noClockText, timeOfDayText } from '../console';
import type { ConsoleControl } from '../console';

/** How often a clock looks at the time. */
const TICK_MS = 250;

/**
 * A clock of the console: the time of day; the time since a key of its group was pressed (a song
 * timer); or a countdown from its length, started the same way. A click starts it again. When it was
 * started is the desk program's, so every page shows the same time. It shows hours, minutes and
 * seconds, or those of them its settings say. Its lettering is small, medium or large: as big as its
 * squares allow at large.
 */
@Component({
  host: {
    '[class]': "'console-control size-' + control().size",
    '[class.running]': 'running()',
    '[style.--clock]': 'control().color || null',
    '[attr.role]': "control().show === 'time' ? null : 'button'",
    '[attr.tabindex]': "editing() || control().show === 'time' ? null : 0",
    '[attr.aria-label]':
      "control().show === 'time' ? null : what() + ' ' + digits() + ': press to start it again'",
    '(click)': 'restart()',
    '(keydown.enter)': 'restart()',
    '(keydown.space)': 'restart(); $event.preventDefault()',
  },
  selector: 'lm-console-clock',
  styleUrl: './console-clock.css',
  templateUrl: './console-clock.html',
})
export class ConsoleClock {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);
  private readonly now = signal(performance.now());

  /** When it was started, in this page's time; undefined while it does not run. */
  private readonly start = computed(() => this.store.consoleClockStarts().get(this.control().id));
  protected readonly running = computed(
    () => this.control().show !== 'time' && this.start() !== undefined,
  );

  /** The time it shows, in the units it shows (hours, minutes and seconds at first). */
  protected readonly digits = computed(() => {
    const control = this.control();
    const units = control.units || ALL_UNITS;
    const now = this.now();
    if (control.show === 'time') return timeOfDayText(new Date(Date.now()), units);
    const start = this.start();
    if (control.show === 'since')
      return start === undefined ? noClockText(units) : clockText((now - start) / 1000, units);
    const left = start === undefined ? control.seconds : control.seconds - (now - start) / 1000;
    return clockText(Math.max(0, Math.ceil(left)), units);
  });

  protected readonly what = computed(() => {
    const control = this.control();
    if (control.label) return control.label;
    if (control.show === 'time') return 'Time';
    const group = control.group ? ` (${control.group})` : '';
    return control.show === 'since' ? `Since${group}` : `Countdown${group}`;
  });

  constructor() {
    const timer = setInterval(() => this.now.set(performance.now()), TICK_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected restart(): void {
    if (this.editing() || this.control().show === 'time') return;
    this.store.startConsoleClock(this.control().id);
  }
}
