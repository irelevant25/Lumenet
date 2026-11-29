import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { ALL_UNITS, clockText, noClockText, timeOfDayText } from '../console';
import type { ConsoleControl } from '../console';

/** How often a clock looks at the time. */
const TICK_MS = 250;

/** How long a clock is held down before it goes back to its start. */
export const CLOCK_HOLD_MS = 1000;

/**
 * A clock of the console: the time of day; the time since a key of its group was pressed (a song
 * timer); or a countdown from its length, started the same way. A click starts it, pauses it where
 * it is and lets it go on; held down for a second it goes back to its start and stays there, a ring
 * filling meanwhile. Its settings can switch the click or the hold off. When it was started, and its
 * pauses, are the desk program's, so every page shows the same time. It shows hours, minutes and
 * seconds, or those of them its settings say. Its lettering is small, medium or large: as big as its
 * squares allow at large.
 */
@Component({
  host: {
    '[class]': "'console-control size-' + control().size",
    '[class.time]': "control().show === 'time'",
    '[class.running]': 'running()',
    '[class.paused]': 'paused()',
    '[class.holding]': 'holding()',
    '[style.--clock]': 'control().color || null',
    '[style.--hold-ms]': "holdMs + 'ms'",
    '[attr.role]': "takesPresses() ? 'button' : null",
    '[attr.tabindex]': 'editing() || !takesPresses() ? null : 0',
    '[attr.aria-label]': 'takesPresses() ? said() : null',
    '(pointerdown)': 'onDown($event)',
    '(pointerup)': 'onUp($event)',
    '(pointercancel)': 'onCancel($event)',
    '(click)': 'onClick($event)',
    '(keydown.enter)': 'onKeyDown($event)',
    '(keydown.space)': 'onKeyDown($event)',
    '(keyup.enter)': 'onKeyUp()',
    '(keyup.space)': 'onKeyUp()',
    '(blur)': 'cancel()',
  },
  selector: 'lm-console-clock',
  styleUrl: './console-clock.css',
  templateUrl: './console-clock.html',
})
export class ConsoleClock {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);
  protected readonly holdMs = CLOCK_HOLD_MS;
  private readonly now = signal(performance.now());

  /** How it was started, in this page's time; undefined while it stands at its start. */
  private readonly run = computed(() => this.store.consoleClocks().get(this.control().id));
  /** A clock that counts (since or down), not the time of day. */
  protected readonly counts = computed(() => this.control().show !== 'time');
  protected readonly running = computed(
    () => this.counts() && this.run() !== undefined && this.run()?.paused === null,
  );
  protected readonly paused = computed(
    () => this.counts() && this.run() !== undefined && this.run()?.paused !== null,
  );
  /** True while it is held down long enough to go back to its start. */
  protected readonly holding = signal(false);
  /** It takes a click or a hold: a clock that counts, whose settings leave one of them on. */
  protected readonly takesPresses = computed(
    () => this.counts() && (this.control().click || this.control().hold),
  );

  /** The time it shows, in the units it shows (hours, minutes and seconds at first). */
  protected readonly digits = computed(() => {
    const control = this.control();
    const units = control.units || ALL_UNITS;
    const now = this.now();
    if (control.show === 'time') return timeOfDayText(new Date(Date.now()), units);
    const run = this.run();
    // The time it has run, never below 0: a click sets the start after the last tick of now.
    const ran = !run ? 0 : (run.paused ?? Math.max(0, now - run.start) / 1000);
    if (control.show === 'since') return run ? clockText(ran, units) : noClockText(units);
    return clockText(Math.max(0, Math.ceil(control.seconds - ran)), units);
  });

  protected readonly what = computed(() => {
    const control = this.control();
    if (control.label) return control.label;
    if (control.show === 'time') return 'Time';
    const group = control.group ? ` (${control.group})` : '';
    return control.show === 'since' ? `Since${group}` : `Countdown${group}`;
  });

  /** What a screen reader says of it: what it is, where it stands, and what a press and a hold do. */
  protected readonly said = computed(() => {
    const control = this.control();
    const state = this.paused() ? 'paused' : this.running() ? 'running' : 'at its start';
    const press = !control.click
      ? ''
      : this.running()
        ? ', press to pause it'
        : this.paused()
          ? ', press to let it go on'
          : ', press to start it';
    const hold = control.hold && this.run() ? ', hold to put it back' : '';
    return `${this.what()} ${this.digits()}, ${state}${press}${hold}`;
  });

  private holdTimer: ReturnType<typeof setTimeout> | null = null;
  /** The hold put it back: the release that follows does nothing. */
  private heldBack = false;
  private pointer: number | null = null;
  private keyDown = false;

  constructor() {
    const timer = setInterval(() => this.now.set(performance.now()), TICK_MS);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
      this.stopHold();
    });
  }

  protected onDown(event: PointerEvent): void {
    if (event.button !== 0 || this.pointer !== null || !this.press()) return;
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
    this.pointer = event.pointerId;
  }

  protected onUp(event: PointerEvent): void {
    if (event.pointerId !== this.pointer) return;
    this.pointer = null;
    this.release();
  }

  protected onCancel(event: PointerEvent): void {
    if (event.pointerId !== this.pointer) return;
    this.pointer = null;
    this.cancel();
  }

  // A click that no pointer made: a screen reader. It starts or pauses, as a short press does.
  protected onClick(event: MouseEvent): void {
    if (event.detail !== 0 || this.editing() || !this.counts() || this.keyDown) return;
    if (this.control().click) this.store.pressConsoleClock(this.control().id);
  }

  protected onKeyDown(event: Event): void {
    event.preventDefault();
    if ((event as KeyboardEvent).repeat || this.keyDown || !this.press()) return;
    this.keyDown = true;
  }

  protected onKeyUp(): void {
    if (!this.keyDown) return;
    this.keyDown = false;
    this.release();
  }

  /** The press is given up (the pointer went elsewhere, the clock lost the focus): nothing happens. */
  protected cancel(): void {
    this.keyDown = false;
    this.heldBack = false;
    this.stopHold();
  }

  // The clock goes down: held for a second, a clock that was started goes back to its start. True
  // when it takes the press at all.
  private press(): boolean {
    if (this.editing() || !this.takesPresses()) return false;
    this.heldBack = false;
    this.stopHold();
    if (this.control().hold && this.run()) {
      this.holding.set(true);
      this.holdTimer = setTimeout(() => {
        this.holdTimer = null;
        this.holding.set(false);
        this.heldBack = true;
        this.store.resetConsoleClock(this.control().id);
      }, CLOCK_HOLD_MS);
    }
    return true;
  }

  // The clock is let go: a short press starts it, pauses it or lets it go on; after a hold, nothing.
  private release(): void {
    this.stopHold();
    if (this.heldBack) {
      this.heldBack = false;
      return;
    }
    if (this.control().click) this.store.pressConsoleClock(this.control().id);
  }

  private stopHold(): void {
    if (this.holdTimer !== null) clearTimeout(this.holdTimer);
    this.holdTimer = null;
    this.holding.set(false);
  }
}
