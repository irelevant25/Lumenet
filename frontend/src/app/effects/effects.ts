import { LampLevel } from '../desk/lamps';

/**
 * Effects: shapes the desk program works out anew for every frame, on lights of the stage plan, in
 * place of stored steps (a circle of the heads, a sine through a row of lights, a rainbow, bars
 * over the cells of LED bars). The desk program keeps them with the project and plays them; the
 * page shows and changes them, and plays their playbacks. See Desk.Effects.cs for how an effect
 * mixes with the faders, memories, sequences and the stack.
 */

/** The most effects a project can have; a device shows as many as its Settings say (64 at first). */
export const MAX_EFFECTS = 512;
/** The effect keys of the independents the desk keeps (Settings says how many the page shows). */
export const EFFECT_INDEPENDENT_COUNT = 32;
/** The speed of an effect, in cycles a minute (BPM). */
export const MIN_EFFECT_SPEED = 0.5;
export const MAX_EFFECT_SPEED = 600;
/** The longest fade in or out, in seconds. */
export const MAX_EFFECT_FADE = 999.9;
/** The most colors a chase, a fade or a pattern can have. */
export const MAX_EFFECT_COLORS = 8;
/** The most layers an effect can have besides itself: four in all. */
export const MAX_EFFECT_LAYERS = 3;
/** What of the sound an effect can follow: '' nothing. */
export type EffectFollows = '' | 'level' | 'bass' | 'mid' | 'treble' | 'beat';
/** What the sound an effect follows changes. */
export type EffectChanges = 'level' | 'size' | 'spread';
/** The longest name. */
export const EFFECT_NAME_LENGTH = 24;

export type EffectKind = 'movement' | 'intensity' | 'color' | 'pixel';
export type EffectDirection = 'forward' | 'back';
export type EffectOrder = 'address' | 'left' | 'center' | 'random';
/**
 * How an effect mixes with what is under it: '' as its kind does (an intensity the higher wins, a
 * color or a pattern takes over, a movement takes over its axes), or it adds, masks or subtracts on
 * top of the rest. A movement mixes as usual or adds.
 */
export type EffectBlend = '' | 'add' | 'mask' | 'subtract';
/** How an effect runs: round and round, or there and back. */
export type EffectRun = 'loop' | 'bounce';
/**
 * What the wave of an intensity moves: '' the brightness, or a channel of a light from the fixture
 * library found by its name (the strobe also at a light's letter S).
 */
export type EffectAttribute =
  | ''
  | 'zoom'
  | 'focus'
  | 'iris'
  | 'gobo'
  | 'goborotation'
  | 'prism'
  | 'strobe'
  | 'temperature'
  | 'frost';
/** The most times an effect can run before it stays at its end. */
export const MAX_EFFECT_TIMES = 999;
/** The fewest and the most points of a movement drawn point by point. */
export const MIN_EFFECT_POINTS = 3;
export const MAX_EFFECT_POINTS = 32;
/** The most times the pan or the tilt of a Lissajous figure swings in a cycle. */
export const MAX_EFFECT_SWINGS = 9;

/** An effect as the desk program keeps it (Effect.cs). */
export interface Effect {
  /** 1 to 64: keys, steps of the stack and the outside name it by this. */
  number: number;
  name: string;
  kind: EffectKind;
  /** One of the shapes of its kind, see EFFECT_SHAPES. */
  shape: string;
  /** The group of the plan it works on; null (or missing) when it names its lights. */
  group?: number | null;
  /** The lights of the plan it works on, by their numbers, when it has no group. */
  lights: number[];
  /** Cycles a minute (BPM). */
  speed: number;
  /** 0 to 100: how big a movement, how deep a wave, how deep the colors, how big a pattern. */
  size: number;
  /** 0 to 100: 0 all lights together, 100 evenly spread over them. */
  spread: number;
  direction: EffectDirection;
  order: EffectOrder;
  /** Lights next to each other that move as one. */
  blocks: number;
  /** Parts of the run, every second one the other way round. */
  wings: number;
  fadeIn: number;
  fadeOut: number;
  /** A pulse: on for this share of a cycle, in per cent; bars: how wide they are. */
  duty: number;
  /** "#ff2000" each; empty for the usual ones. */
  colors: string[];
  /** A movement around a center of its own: pan and tilt in per cent; null to move around where a head points. */
  centerPan?: number | null;
  centerTilt?: number | null;
  /** Degrees: the way of a line, of a gradient, of bars or a rainbow over the plan. 0 to the right, 90 to the front. */
  angle: number;
  /** Where a ripple starts, squares from the left and from the back of the stage; null for the middle of its lights. */
  pointX?: number | null;
  pointY?: number | null;
  /** Chooses the random order and the random shapes. */
  seed: number;
  /** How it mixes; '' (or missing, from an older desk program) as its kind does. */
  blend?: EffectBlend;
  /** A movement: how wide and how high its shape is, per cent of its size (100 when missing). */
  width?: number;
  height?: number;
  /** A movement: degrees its shape is turned, clockwise as the preview shows it. */
  rotation?: number;
  /** A Lissajous figure: how many times the pan and the tilt swing in a cycle (3 and 2 when missing). */
  panSwings?: number;
  tiltSwings?: number;
  /** A drawn movement: its points, pan and tilt in turn, -50 to 50 per cent from its middle (the tilt down). */
  points?: number[];
  /** A drawn movement: a smooth curve through its points. */
  smooth?: boolean;
  /** Round and round, or there and back ('loop' when missing). */
  run?: EffectRun;
  /** How many cycles it runs before it stays at its end; 0 (or missing) for ever. */
  times?: number;
  /** Where in its cycle it starts, per cent. */
  offset?: number;
  /** An intensity: what its wave moves; '' (or missing) the brightness. */
  attribute?: EffectAttribute;
  /** An intensity on an attribute: where the bottom and the top of its wave put the channel, per cent (0 and 100 when missing). */
  low?: number;
  high?: number;
  /**
   * Its layers besides itself (up to 3), each an effect of its own kind on lights of its own, played
   * with it at its speed times the layer's speedFactor; a layer's number, name, speed, fades, run and
   * times are its effect's.
   */
  layers?: Effect[];
  /** A layer: how fast it runs as a share of its effect's speed (1 when missing). */
  speedFactor?: number;
  /** What of the sound it follows; '' (or missing) nothing. */
  follows?: EffectFollows;
  /** The sound input it hears, as a Sound to light names it: '' the PC's default input. */
  input?: string;
  /** What the sound changes ('level' when missing). */
  changes?: EffectChanges;
  /** How much the sound changes it, per cent (100 when missing). */
  depth?: number;
  /**
   * True for a layer that is switched off: it stays as it is but gives nothing while the effect plays.
   * The effect itself (its layer 1) can be off while it has other layers; alone it is never off.
   */
  disabled?: boolean;
}

/** The playback of an effect: whether it runs, its fader, its live values. None of it is stored. */
export interface EffectPlayback {
  number: number;
  /** From its start until its fader is down at zero, and while a sequence plays it. */
  running: boolean;
  /** Its fader, 0 to 255. */
  level: number;
  /**
   * How strongly the sequences play it, 0 to 255; it leaves the fader alone, and the higher of the
   * two counts. Missing from a desk program from before sequences could play effects.
   */
  played?: number;
  /** Its live speed (BPM), size and spread (per cent). */
  speed: number;
  size: number;
  spread: number;
  /** True while its key moves its fader up or down, in the effect's fade times. */
  fading: boolean;
  /** Cycles since it started. */
  phase: number;
  /** The speed it really runs at: its own, times the tempo over 120 while RATE is lit. */
  bpm: number;
  /** True while its live values differ from the effect's own. */
  changed: boolean;
}

/** What the running effects give the channels they touch, as the desk program mixes it (before a solo, the limits, the master and blackout). */
export interface EffectLevels {
  /** Channels, counted from 1 through the universes. */
  channels: number[];
  levels: number[];
}

/** One round of an effect, sampled for the preview. */
export interface EffectPreview {
  kind: EffectKind;
  frames: number;
  items: EffectPreviewItem[];
  /** How many cycles the round takes: 2 for an effect that runs there and back (1 when missing). */
  cycles?: number;
}

/** A light, or a pixel (a cell of a light), of a preview. */
export interface EffectPreviewItem {
  light: number;
  /** For a pixel its cell, from 0; -1 for a light. */
  cell: number;
  /** Where it is on the plan, in squares. */
  x: number;
  y: number;
  /** A movement: pan and tilt at each moment, 0 to 1. */
  pan: number[];
  tilt: number[];
  /** An intensity or a pixel: how bright, 0 to 1. */
  levels: number[];
  /** A color or a pixel: "#ff2000" at each moment. */
  colors: string[];
}

/** A control of a playback, as SetEffectControl takes it: the keys, the fader, the live values. */
export type EffectControl = 'go' | 'toggle' | 'level' | 'speed' | 'size' | 'spread' | 'reset';

/**
 * The key of an effect: 1 where there is no effect, 2 for an effect that does not run, 3 while it
 * runs. It blinks while the key moves its fader up or down.
 */
export function effectLamp(
  effect: Effect | undefined,
  playback: EffectPlayback | undefined,
): LampLevel {
  if (!effect) return 1;
  return playback?.running ? 3 : 2;
}

/**
 * What the faders show, with what the running effects give in place of the channels they touch: the
 * desk program mixes those with the rest, so their level is taken as it comes.
 */
export function withEffectLevels(
  shown: number[],
  effects: EffectLevels | null | undefined,
): number[] {
  if (!effects) return shown;
  for (let index = 0; index < effects.channels.length; index++) {
    const channel = effects.channels[index] - 1;
    if (channel >= 0 && channel < shown.length) shown[channel] = effects.levels[index];
  }
  return shown;
}
