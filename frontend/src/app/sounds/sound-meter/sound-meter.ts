import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import {
  BEAT_FLASH_MS,
  bpmText,
  type SoundInputView,
  spectrumBars,
  unheardText,
} from '../sound-to-light';

/**
 * What a sound input hears, as bars: the lows, the middles and the highs, or 8, 16 or 32 bars of the
 * sound from low to high; the loudness of the whole sound under them, a lamp that flashes on every beat,
 * and the tempo. An input that is not heard says why. Dimmed while its input is off. It fills its box:
 * the console's Sound to light control.
 */
@Component({
  host: {
    '[class.off]': '!on()',
    '[style.--meter]': 'color() || null',
    '[style.--bars]': 'bars().length',
    '[style.--bar-gap.px]': 'gap()',
    role: 'img',
    '[attr.aria-label]': 'said()',
  },
  selector: 'lm-sound-meter',
  styleUrl: './sound-meter.css',
  templateUrl: './sound-meter.html',
})
export class SoundMeter {
  /** The input it shows; null until the desk program says. */
  readonly input = input<SoundInputView | null>(null);
  /** False while its input is off: the bars move, dimmed. */
  readonly on = input(true);
  /** The color of the bars; empty for the color of the sounds. */
  readonly color = input('');
  /** How many bars: 3, the lows, the middles and the highs; or 8, 16 or 32, the sound from low to high. */
  readonly count = input(3);

  /** True for a moment after each beat. */
  protected readonly beat = signal(false);

  protected readonly heard = computed(() => this.input()?.state === 'listening');
  protected readonly bars = computed(() => {
    const heard = this.input();
    if (this.count() <= 3)
      return [
        { name: 'Lows', value: heard?.bass ?? 0 },
        { name: 'Middles', value: heard?.mid ?? 0 },
        { name: 'Highs', value: heard?.treble ?? 0 },
      ];
    return spectrumBars(heard?.bands ?? [], this.count()).map((value) => ({ name: '', value }));
  });
  /** The room between the bars: less the more of them there are. */
  protected readonly gap = computed(() => {
    const count = this.bars().length;
    return count >= 32 ? 2 : count >= 16 ? 3 : count >= 8 ? 4 : 6;
  });
  protected readonly level = computed(() => this.input()?.level ?? 0);
  protected readonly bpm = computed(() => bpmText(this.input()));
  protected readonly unheard = computed(() => unheardText(this.input()));
  protected readonly said = computed(() => {
    const heard = this.input();
    if (!heard || heard.state !== 'listening') return this.unheard();
    const tempo = heard.bpm ? `${heard.bpm} beats per minute` : 'no tempo yet';
    return `${this.on() ? '' : 'Off: '}${heard.name} hears ${tempo}`;
  });

  private beats = -1;
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    // the lamp lights when the count of beats goes up, and goes out a moment later
    effect(() => {
      const beats = this.input()?.beats ?? -1;
      untracked(() => {
        if (this.beats >= 0 && beats > this.beats) this.flash();
        this.beats = beats;
      });
    });
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  private flash(): void {
    this.beat.set(true);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.beat.set(false), BEAT_FLASH_MS);
  }
}
