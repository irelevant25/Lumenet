import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { Fader, FaderMark } from '../../shared/fader/fader';
import { DECIBEL_MARKS } from '../../sounds/sounds';
import {
  ConsoleControl,
  ConsoleTarget,
  consoleFaderName,
  slidersStand,
  toneOf,
  valueText,
} from '../console';

// The tones a fader of the desk has a color for (fader.css); the rest take the amber of the system.
const FADER_TONES = new Set(['channel', 'memory', 'effect', 'sound', 'system']);

/** A fader of a slider as it shows: where it stands, what it says, and its name for MIDI. */
interface Strip {
  readonly target: ConsoleTarget;
  readonly name: string;
  readonly place: number;
  readonly value: string;
  readonly fader: string;
  readonly marks: readonly FaderMark[];
}

/**
 * A slider of the console: one fader, or several side by side, each moving what it drives as that
 * fader on the desk would (DeskStore.moveConsoleFader). They stand while each has as much room down
 * as across, and lie one under the other otherwise. Each says its name for MIDI and OSC
 * ("fader.console.12.3", see consoleFaderName), so that Listen of the MIDI panel can pick it.
 */
@Component({
  host: {
    class: 'console-control',
    '[class.lying]': '!stand()',
    '[style.--faders]': 'strips().length',
  },
  imports: [Fader],
  selector: 'lm-console-slider',
  styleUrl: './console-slider.css',
  templateUrl: './console-slider.html',
})
export class ConsoleSlider {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);

  protected readonly stand = computed(() =>
    slidersStand(this.control(), this.control().targets.length),
  );
  protected readonly tone = computed(() => {
    if (this.control().color) return 'system';
    const tone = toneOf(this.control().targets[0]);
    return FADER_TONES.has(tone) ? tone : tone === 'sequence' ? 'memory' : 'system';
  });

  protected readonly strips = computed<readonly Strip[]>(() =>
    this.control().targets.map((target, index) => ({
      target,
      name:
        this.control().targets.length === 1 && this.control().label
          ? this.control().label
          : this.store.consoleTargetName(target) || `Fader ${index + 1}`,
      place: this.store.consoleFaderPlace(target),
      value: valueText(target.kind, this.store.consoleFaderValue(target)),
      fader: consoleFaderName(this.control().id, index + 1),
      // the volume in decibels has the scale of a mixer's fader
      marks: target.kind === 'sound-volume' ? DECIBEL_MARKS : [],
    })),
  );

  protected move(target: ConsoleTarget, place: number): void {
    if (!this.editing()) this.store.moveConsoleFader(target, place);
  }
}
