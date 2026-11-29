import type { SoundInputChoice, SoundInputView, SoundToLightView } from '../desk/hub-contract';
import type { LampLevel } from '../desk/lamps';

/*
 * Sound to light: music on a sound input of the PC, or what the PC plays on one of its outputs, plays
 * the desk. Each Sound to light control of the console names its input (none for the PC's default
 * recording device; an output after OUTPUT_MARK), and the desk program hears every input the console
 * names: its tempo sets the rate's while RATE is lit, and its beats flash the lit buttons of the beat
 * that follow it. A press on a Sound to light switches its input off and on; the key Sound to light
 * switches every input.
 */

export type { SoundInputChoice, SoundInputView, SoundToLightView };

/** What a page knows before the desk program said: no input heard. */
export const NO_SOUND_TO_LIGHT: SoundToLightView = { inputs: [] };

/**
 * What a Sound to light names an output with, before its name: "output:Speakers (Realtek(R) Audio)".
 * The mark alone is the PC's default output.
 */
export const OUTPUT_MARK = 'output:';

/** True when a Sound to light names an output (what the PC plays on it), not an input. */
export function namesOutput(input: string): boolean {
  return input.startsWith(OUTPUT_MARK);
}

/** The name of the input or output a Sound to light names, without the mark; empty for the PC's default. */
export function nameOf(input: string): string {
  return namesOutput(input) ? input.slice(OUTPUT_MARK.length) : input;
}

/** What a Sound to light hears, in words: the name of its input, or "Output: " and the name of its output. */
export function sourceText(input: string, name = nameOf(input)): string {
  if (!namesOutput(input)) return name || "The PC's default input";
  return name ? `Output: ${name}` : "The PC's default output";
}

/** How long the beat lamp stays lit after a beat, in milliseconds. */
export const BEAT_FLASH_MS = 120;

/** What a Sound to light control hears: the view of its input, by the name the console gives it; null until the desk program says. */
export function inputOf(light: SoundToLightView, input: string): SoundInputView | null {
  return light.inputs.find((heard) => heard.input === input) ?? null;
}

/**
 * The key Sound to light: full while an input is on and heard, half while one is on but none is heard
 * (not there), faint while none is on, as with no Sound to light on the console at all.
 */
export function lightLamp(light: SoundToLightView): LampLevel {
  const on = light.inputs.filter((input) => input.on);
  if (on.length === 0) return 1;
  return on.some((input) => input.state === 'listening') ? 3 : 2;
}

/** The bars a Sound to light can show: the lows, the middles and the highs; or more, the sound from low to high. */
export const BAR_COUNTS = [3, 8, 16, 32] as const;

/**
 * The bands the desk program hears (32, from low to high, each 0 to 1) as so many bars: each the loudest of
 * its share of them. None heard: every bar empty.
 */
export function spectrumBars(bands: readonly number[], count: number): number[] {
  return Array.from({ length: count }, (_, bar) => {
    const from = Math.floor((bar * bands.length) / count);
    const to = Math.max(from + 1, Math.floor(((bar + 1) * bands.length) / count));
    return Math.max(0, ...bands.slice(from, to));
  });
}

/** The tempo as the meter shows it: "128 BPM", or a dash until the beats agree on one. */
export function bpmText(input: SoundInputView | null): string {
  return input?.bpm ? `${input.bpm} BPM` : '– BPM';
}

/** What a Sound to light says of its input when it cannot show bars: why it is not heard. */
export function unheardText(input: SoundInputView | null): string {
  if (!input) return 'Waiting for the desk program.';
  return input.problem ?? 'Not heard.';
}
