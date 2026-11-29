import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { SoundMeter } from '../../sounds/sound-meter/sound-meter';
import { inputOf, sourceText } from '../../sounds/sound-to-light';
import type { ConsoleControl } from '../console';

/**
 * Sound to light on the console: what its own sound input hears (its bars, its beat and its tempo, see
 * SoundMeter), the name of the input under them, and a button that switches that input off and on. Its
 * settings name the input (none for the PC's default recording device) or an output of the PC (what
 * plays on it), which the desk program hears while the console has the control. Its color is the bars'.
 * While the console is laid out it is only moved.
 */
@Component({
  host: {
    class: 'console-control',
    '[class.on]': 'on()',
    '[style.--meter-edge]': 'control().color || null',
    '[attr.role]': "editing() ? null : 'button'",
    '[attr.tabindex]': 'editing() ? null : 0',
    '[attr.aria-pressed]': 'editing() ? null : on()',
    '[attr.aria-label]': 'editing() ? null : said()',
    '(click)': 'toggle()',
    '(keydown.enter)': 'toggle()',
    '(keydown.space)': 'toggle(); $event.preventDefault()',
  },
  imports: [SoundMeter],
  selector: 'lm-console-music',
  styleUrl: './console-music.css',
  templateUrl: './console-music.html',
})
export class ConsoleMusic {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);
  /** What its input hears; null until the desk program says. */
  protected readonly heard = computed(() =>
    inputOf(this.store.soundToLight(), this.control().input),
  );
  protected readonly on = computed(() => this.heard()?.on ?? true);
  protected readonly title = computed(() => this.control().label || 'Sound to light');
  /** The input (or output) by the PC's name for it, or as the settings name it while it is not there. */
  protected readonly inputText = computed(() =>
    sourceText(this.control().input, this.heard()?.name || undefined),
  );
  protected readonly said = computed(
    () =>
      `${this.title()}, ${this.inputText()}, ${this.on() ? 'on' : 'off'}: press to switch it ${this.on() ? 'off' : 'on'}`,
  );

  protected toggle(): void {
    if (!this.editing()) this.store.toggleSoundInput(this.control().input);
  }
}
