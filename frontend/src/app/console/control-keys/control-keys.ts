import { Component, DestroyRef, computed, inject, input } from '@angular/core';
import { shortcutName } from '../../desk/desk-actions';
import { DeskSettings } from '../../desk/desk-settings';
import { DeskStore } from '../../desk/desk-store';
import { Keyboard } from '../../desk/keyboard';
import { DeskMidi } from '../../midi/desk-midi';
import type { MidiMapping } from '../../midi/midi';
import { controlText } from '../../midi/midi-targets';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { consoleFaderName, consoleKey } from '../console';
import type { ConsoleControl } from '../console';

/** A key or a fader of a control, which MIDI controllers, OSC and (a key) a shortcut reach. */
interface Reached {
  /** Its name: "console.12", "console.12.2.3", "fader.console.12.3". */
  readonly name: string;
  /** What it is on the control: "Front in Red", "Fader 2: Back", "Pan". */
  readonly label: string;
  /** True for a key, which has a shortcut too. */
  readonly key: boolean;
}

/**
 * The keys and faders of a control in its settings, each with the MIDI controls that work it and,
 * for a key, its shortcut: Learn waits for the next control that moves on a controller (as Learn of
 * Settings, MIDI), Shortcut for the next keys pressed (as Set of Settings, Keyboard), and ✕ takes one
 * away. A button has one key, a matrix a key for each row and color; a slider a fader for each of its
 * faders, a knob one, a pad two (its pan and its tilt). MIDI is set on the PC only: another device
 * sees the controls and sets the shortcuts, which are its own.
 */
@Component({
  host: { '(keydown.escape)': 'stop()' },
  imports: [LampButton],
  selector: 'lm-control-keys',
  styleUrl: './control-keys.css',
  templateUrl: './control-keys.html',
})
export class ControlKeys {
  readonly control = input.required<ConsoleControl>();

  protected readonly midi = inject(DeskMidi);
  protected readonly keyboard = inject(Keyboard);
  private readonly settings = inject(DeskSettings);
  private readonly store = inject(DeskStore);

  /** True where MIDI is set: on the PC, with a desk program that knows MIDI. */
  protected readonly midiHere = computed(
    () => this.store.lan()?.local !== false && this.midi.state() !== null,
  );

  /** What Learn waits for; null while it waits for nothing. */
  protected readonly learning = computed(() => this.midi.state()?.learning ?? null);

  /** The control's keys and faders. */
  protected readonly reached = computed<readonly Reached[]>(() => {
    const control = this.control();
    const id = control.id;
    switch (control.kind) {
      case 'button':
        return [{ name: consoleKey(id), label: 'The button', key: true }];
      case 'matrix':
        return control.targets.flatMap((target, row) =>
          control.colors.map((swatch, column) => ({
            name: consoleKey(id, row + 1, column + 1),
            label: `${this.store.consoleTargetName(target) || `Row ${row + 1}`} in ${swatch.name || swatch.color}`,
            key: true,
          })),
        );
      case 'slider':
        return control.targets.map((target, index) => ({
          name: consoleFaderName(id, index + 1),
          label: `Fader ${index + 1}: ${this.store.consoleTargetName(target)}`,
          key: false,
        }));
      case 'knob':
        return [{ name: consoleFaderName(id, 1), label: 'The knob', key: false }];
      case 'pad':
        return [
          { name: consoleFaderName(id, 1), label: 'Pan (across)', key: false },
          { name: consoleFaderName(id, 2), label: 'Tilt (up and down)', key: false },
        ];
      default:
        return [];
    }
  });

  // The mappings of the PC by what they work.
  private readonly byName = computed(() => {
    const byName = new Map<string, MidiMapping[]>();
    for (const mapping of this.midi.state()?.mappings ?? [])
      byName.set(mapping.target, [...(byName.get(mapping.target) ?? []), mapping]);
    return byName;
  });

  constructor() {
    // Closed (another control chosen, the panel gone): Learn and a shortcut that wait for one of its keys stop.
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  /** The MIDI controls that work a key or fader. */
  protected mappingsOf(name: string): readonly MidiMapping[] {
    return this.byName().get(name) ?? [];
  }

  /** A MIDI control, as the list says it: "nanoKONTROL2: CC 0, channel 1". */
  protected mappingText(mapping: MidiMapping): string {
    return `${mapping.device}: ${controlText(mapping)}`;
  }

  /** The shortcut of a key, as Settings, Keyboard says it; empty for none. */
  protected shortcutOf(name: string): string {
    const keys = this.settings.shortcuts()[name];
    return keys ? shortcutName(keys) : '';
  }

  /** Learn: the next control that moves on a controller works this key or fader; pressed again, it stops. */
  protected learn(name: string): void {
    void this.midi.learn(this.learning() === name ? null : name);
  }

  /** A MIDI control works it no more. */
  protected unmap(mapping: MidiMapping): void {
    const mappings = this.midi.state()?.mappings ?? [];
    void this.midi.setMappings(mappings.filter((other) => other !== mapping));
  }

  /** Shortcut: the next keys pressed become the shortcut of this key; pressed again, it stops. */
  protected record(name: string): void {
    if (this.keyboard.recording() === name) this.keyboard.cancelRecording();
    else this.keyboard.record(name);
  }

  protected clearShortcut(name: string): void {
    this.keyboard.clear(name);
  }

  /** Stops what waits for one of its keys or faders: Learn, and a shortcut being recorded (Esc too). */
  protected stop(): void {
    const names = new Set(this.reached().map((item) => item.name));
    const learning = this.learning();
    if (learning !== null && names.has(learning)) void this.midi.learn(null);
    const recording = this.keyboard.recording();
    if (recording !== null && names.has(recording)) this.keyboard.cancelRecording();
  }
}
