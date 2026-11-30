import { Component, computed, inject } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import type { TimecodeView } from '../midi';
import { DeskMidi } from '../desk-midi';

/** The timecode while the desk program has said nothing of it: off. */
const NO_TIMECODE: TimecodeView = { source: 'off', state: 'off', problem: null, port: 6454 };

/**
 * The timecode on the MIDI panel: where the timecode from outside comes from, which cues of the stack
 * can come at (their window of the moment offers Timecode beside the sounds): nowhere, MIDI timecode from
 * the MIDI devices the desk uses, or Art-Net timecode on the UDP port of Art-Net (6454). It shows the time
 * that comes in. It belongs to the PC, as MIDI and OSC do.
 */
@Component({
  selector: 'lm-timecode-panel',
  styleUrl: './timecode-panel.css',
  templateUrl: './timecode-panel.html',
})
export class TimecodePanel {
  private readonly midi = inject(DeskMidi);
  private readonly store = inject(DeskStore);

  protected readonly timecode = computed(() => this.midi.state()?.timecode ?? NO_TIMECODE);

  /** False for a desk program of before the timecode: the panel says so and offers nothing. */
  protected readonly known = computed(() => this.midi.state()?.timecode !== undefined);

  /** The time that comes in now with its rate, "01:02:03:04 (25)"; null while none comes. */
  protected readonly now = computed(() => this.store.playback().timecode ?? null);

  /** What the timecode is doing, in words. */
  protected readonly said = computed(() => {
    const timecode = this.timecode();
    if (timecode.state === 'failed') return timecode.problem ?? 'The port of Art-Net cannot be used.';
    switch (timecode.source) {
      case 'midi':
        return 'From the MIDI devices the desk uses.';
      case 'artnet':
        return `Listening for Art-Net timecode on UDP port ${timecode.port}.`;
      default:
        return 'Off.';
    }
  });

  protected choose(event: Event): void {
    void this.midi.setTimecode((event.target as HTMLSelectElement).value);
  }
}
