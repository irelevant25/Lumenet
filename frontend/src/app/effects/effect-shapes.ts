import type { StageLight, StagePlan } from '../desk/desk-types';
import {
  Effect,
  EffectAttribute,
  EffectBlend,
  EffectChanges,
  EffectFollows,
  EffectKind,
  EffectOrder,
  EffectRun,
  MAX_EFFECT_SPEED,
  MIN_EFFECT_SPEED,
} from './effects';

/**
 * The shapes of the effects and what the editor and the views say about them: the kinds and shapes
 * on offer, a new effect, which lights fit a kind, the scale of the live speed fader, and how often
 * an effect flashes. Apart from effects.ts so that only the views that need it load it.
 */

/** The kinds, in the order the editor offers them. */
export const EFFECT_KINDS: readonly { readonly kind: EffectKind; readonly label: string }[] = [
  { kind: 'movement', label: 'Movement' },
  { kind: 'intensity', label: 'Intensity' },
  { kind: 'color', label: 'Color' },
  { kind: 'pixel', label: 'Pixel' },
];

/** The shapes of each kind, in the order the editor offers them. */
export const EFFECT_SHAPES: Readonly<
  Record<EffectKind, readonly { readonly shape: string; readonly label: string }[]>
> = {
  movement: [
    { shape: 'circle', label: 'Circle' },
    { shape: 'eight', label: 'Figure 8' },
    { shape: 'pan', label: 'Pan swing' },
    { shape: 'tilt', label: 'Tilt swing' },
    { shape: 'line', label: 'Line' },
    { shape: 'random', label: 'Random' },
    { shape: 'square', label: 'Square' },
    { shape: 'triangle', label: 'Triangle' },
    { shape: 'lissajous', label: 'Lissajous' },
    { shape: 'drawn', label: 'Drawn' },
  ],
  intensity: [
    { shape: 'sine', label: 'Sine' },
    { shape: 'rampup', label: 'Ramp up' },
    { shape: 'rampdown', label: 'Ramp down' },
    { shape: 'pulse', label: 'Pulse' },
    { shape: 'random', label: 'Flicker' },
    { shape: 'triangle', label: 'Triangle' },
    { shape: 'steps', label: 'Steps' },
    { shape: 'smooth', label: 'Smooth random' },
  ],
  color: [
    { shape: 'rainbow', label: 'Rainbow' },
    { shape: 'chase', label: 'Chase' },
    { shape: 'fade', label: 'Fade' },
  ],
  pixel: [
    { shape: 'gradient', label: 'Gradient' },
    { shape: 'ripple', label: 'Ripple' },
    { shape: 'plasma', label: 'Plasma' },
    { shape: 'rainbow', label: 'Rainbow' },
    { shape: 'bars', label: 'Bars' },
    { shape: 'sparkle', label: 'Sparkle' },
    { shape: 'wipe', label: 'Wipe' },
    { shape: 'checker', label: 'Checker' },
    { shape: 'spiral', label: 'Spiral' },
    { shape: 'fire', label: 'Fire' },
    { shape: 'rain', label: 'Rain' },
  ],
};

/**
 * The ways an effect can mix, as the editor offers them for its kind: as usual first. A movement,
 * and an intensity on an attribute, take over or add.
 */
export function effectBlends(
  kind: EffectKind,
  attribute: EffectAttribute = '',
): readonly { readonly blend: EffectBlend; readonly label: string }[] {
  const usual: Record<EffectKind, string> = {
    movement: 'As usual: takes over',
    intensity: 'As usual: the higher wins',
    color: 'As usual: takes over',
    pixel: 'As usual: paints over',
  };
  const add = { blend: 'add' as const, label: 'Adds' };
  return kind === 'movement' || (kind === 'intensity' && attribute !== '')
    ? [{ blend: '', label: usual.movement }, add]
    : [
        { blend: '', label: usual[kind] },
        add,
        { blend: 'mask', label: 'Masks' },
        { blend: 'subtract', label: 'Subtracts' },
      ];
}

/**
 * The angle a pattern gets when it is chosen while its angle is still 0: rain falls to the front
 * of the stage, fire rises to its back (a wall of lights drawn on the plan as seen from the hall).
 */
export const SHAPE_ANGLES: Readonly<Record<string, number>> = { rain: 90, fire: 270 };

/** The ways an effect runs, as the editor offers them. */
export const EFFECT_RUNS: readonly { readonly run: EffectRun; readonly label: string }[] = [
  { run: 'loop', label: 'In a loop' },
  { run: 'bounce', label: 'There and back' },
];

/** The points a drawn movement starts with: a diamond, pan and tilt in turn, in per cent. */
export const FIRST_POINTS: readonly number[] = [0, -50, 50, 0, 0, 50, -50, 0];

/** What an intensity can move, as the editor offers it: the brightness first. */
export const EFFECT_ATTRIBUTES: readonly {
  readonly attribute: EffectAttribute;
  readonly label: string;
}[] = [
  { attribute: '', label: 'The brightness' },
  { attribute: 'zoom', label: 'Zoom' },
  { attribute: 'focus', label: 'Focus' },
  { attribute: 'iris', label: 'Iris' },
  { attribute: 'gobo', label: 'Gobo wheel' },
  { attribute: 'goborotation', label: 'Gobo rotation' },
  { attribute: 'prism', label: 'Prism' },
  { attribute: 'strobe', label: 'Strobe' },
  { attribute: 'temperature', label: 'Color temperature' },
  { attribute: 'frost', label: 'Frost' },
];

/** What of the sound an effect can follow, as the editor offers it: nothing first. */
export const EFFECT_FOLLOWS: readonly {
  readonly follows: EffectFollows;
  readonly label: string;
}[] = [
  { follows: '', label: 'Nothing' },
  { follows: 'level', label: 'The loudness' },
  { follows: 'bass', label: 'The bass' },
  { follows: 'mid', label: 'The middles' },
  { follows: 'treble', label: 'The highs' },
  { follows: 'beat', label: 'The beat' },
];

/** What the sound an effect follows can change. */
export const EFFECT_CHANGES: readonly {
  readonly changes: EffectChanges;
  readonly label: string;
}[] = [
  { changes: 'level', label: 'Its level' },
  { changes: 'size', label: 'Its size' },
  { changes: 'spread', label: 'Its spread' },
];

/** How fast a layer can run, as a share of its effect's speed. */
export const SPEED_FACTORS: readonly { readonly factor: number; readonly label: string }[] = [
  { factor: 0.25, label: 'A quarter of the effect' },
  { factor: 0.5, label: 'Half the effect' },
  { factor: 1, label: 'The effect' },
  { factor: 2, label: 'Twice the effect' },
  { factor: 3, label: '3 times the effect' },
  { factor: 4, label: '4 times the effect' },
];

/**
 * A layer of an effect as an effect of its own, for its preview: at its share of the effect's speed
 * (0.5 to 600 BPM, as the desk program takes a speed), as the effect runs, as many times as it runs.
 * Layer 0 is the effect itself.
 */
export function layerAsEffect(effect: Effect, layer: number): Effect {
  const own = effect.layers?.[layer - 1];
  if (layer === 0 || !own) return effect;
  const factor = own.speedFactor ?? 1;
  return {
    ...own,
    number: effect.number,
    name: effect.name,
    speed: Math.min(
      MAX_EFFECT_SPEED,
      Math.max(MIN_EFFECT_SPEED, Math.round(effect.speed * factor * 10) / 10),
    ),
    fadeIn: 0,
    fadeOut: 0,
    run: effect.run ?? 'loop',
    times: effect.times ?? 0,
    layers: [],
    speedFactor: 1,
  };
}

/**
 * A layer's own size or spread as the live one of its effect's run scales the effect's own, 0 to 100,
 * as the desk program plays it: a live size of 50 for an effect of 100 halves the sizes of its layers.
 */
export function scaledByLive(own: number, live: number, effects: number): number {
  return effects > 0 ? Math.min(100, Math.max(0, Math.round((own * live) / effects))) : own;
}

/** What the editor calls an attribute: "Gobo rotation". */
export function attributeLabel(attribute: EffectAttribute): string {
  return EFFECT_ATTRIBUTES.find((item) => item.attribute === attribute)?.label ?? attribute;
}

/**
 * The channel of a kind of light that does an attribute, its place among the kind's channels; -1
 * for none. As the desk program finds it (EffectAttributes.cs): by the channel's name, the better
 * one where two fit (a prism's rotation before the prism).
 */
export function attributeChannel(
  channels: readonly { readonly name: string; readonly code: string }[],
  attribute: EffectAttribute,
): number {
  let found = -1;
  let best = 0;
  channels.forEach((channel, index) => {
    const fit = attributeFit(channel, attribute);
    if (fit > best) {
      found = index;
      best = fit;
    }
  });
  return found;
}

function attributeFit(channel: { name: string; code: string }, attribute: EffectAttribute): number {
  if (channel.code === 'F') return 0; // the fine part of another channel
  const name = channel.name.toLowerCase();
  const gobo = name.includes('gobo');
  const turns = name.includes('rot') || name.includes('spin') || name.includes('index');
  const wheel = name.includes('wheel');
  switch (attribute) {
    case 'zoom':
    case 'focus':
    case 'iris':
    case 'frost':
      return name.includes(attribute) ? 1 : 0;
    // "Rotating Gobo Wheel" chooses the gobos that turn: a gobo wheel, and a gobo rotation only where
    // the light has no "Gobo Rotation" of its own
    case 'gobo':
      return gobo && !turns ? 2 : gobo && wheel ? 1 : 0;
    case 'goborotation':
      return gobo && turns ? (wheel ? 1 : 2) : 0;
    case 'prism':
      return name.includes('prism') ? (turns ? 2 : 1) : 0;
    case 'strobe':
      return name.includes('strobe') ? 2 : channel.code === 'S' || name.includes('shutter') ? 1 : 0;
    case 'temperature':
      return ['temp', 'cto', 'ctb', 'ctc'].some((part) => name.includes(part)) ? 1 : 0;
    default:
      return 0;
  }
}

export const EFFECT_ORDERS: readonly { readonly order: EffectOrder; readonly label: string }[] = [
  { order: 'address', label: 'By address' },
  { order: 'left', label: 'From the left' },
  { order: 'center', label: 'From the middle out' },
  { order: 'random', label: 'At random' },
];

/** What the editor calls a kind: "Movement". */
export function kindLabel(kind: EffectKind): string {
  return EFFECT_KINDS.find((item) => item.kind === kind)?.label ?? kind;
}

/** What the editor calls a shape: "Figure 8". */
export function shapeLabel(kind: EffectKind, shape: string): string {
  return EFFECT_SHAPES[kind]?.find((item) => item.shape === shape)?.label ?? shape;
}

/** The colors of a new chase, fade or pattern of each kind (empty: the shape's own). */
const NEW_COLORS: Readonly<Record<EffectKind, string[]>> = {
  movement: [],
  intensity: [],
  color: [],
  pixel: ['#ff2000'],
};

/**
 * A new effect of a kind, as the editor makes it: the kind's first shape, at a speed that suits it
 * (a circle every four seconds, a sine every second, a rainbow every six), on every light of the
 * plan that can do what the kind does. A movement goes around a center of its own, the middle of
 * the heads' range, which the preview moves.
 */
export function newEffect(
  number: number,
  kind: EffectKind,
  plan: Pick<StagePlan, 'lights' | 'types'>,
): Effect {
  const shape = EFFECT_SHAPES[kind][0].shape;
  const speeds: Record<EffectKind, number> = { movement: 15, intensity: 60, color: 10, pixel: 30 };
  return {
    number,
    name: shapeLabel(kind, shape),
    kind,
    shape,
    group: null,
    lights: plan.lights.filter((light) => fitsKind(light, kind, plan)).map((light) => light.id),
    speed: speeds[kind],
    size: kind === 'movement' ? 30 : 100,
    spread: kind === 'movement' ? 0 : 100,
    direction: 'forward',
    order: 'address',
    blocks: 1,
    wings: 1,
    fadeIn: kind === 'movement' ? 1 : 0,
    fadeOut: kind === 'movement' ? 1 : 0,
    duty: 50,
    colors: NEW_COLORS[kind],
    centerPan: kind === 'movement' ? 50 : null,
    centerTilt: kind === 'movement' ? 50 : null,
    angle: 0,
    pointX: null,
    pointY: null,
    seed: 0,
    blend: '',
    width: 100,
    height: 100,
    rotation: 0,
    panSwings: 3,
    tiltSwings: 2,
    points: [],
    smooth: false,
    run: 'loop',
    times: 0,
    offset: 0,
    attribute: '',
    low: 0,
    high: 100,
  };
}

/**
 * True for a light that can do what an effect of the kind does, as the desk program sees it: a head
 * (a pan or a tilt) for a movement, a light with colors or a color wheel for a color, any light
 * that gives light for an intensity or a pattern, a light with the channel for an intensity on an
 * attribute (a zoom, the strobe). A device (a hazer) takes no part.
 */
export function fitsKind(
  light: StageLight,
  kind: EffectKind,
  plan: Pick<StagePlan, 'types'>,
  attribute: EffectAttribute = '',
): boolean {
  const letters = light.channels;
  const has = (pattern: RegExp) => pattern.test(letters);
  if (kind === 'intensity' && attribute !== '') {
    const type = light.type == null ? undefined : plan.types.find((item) => item.id === light.type);
    if (type && attributeChannel(type.channels, attribute) >= 0) return true;
    return attribute === 'strobe' && has(/S/);
  }
  if (!has(/[DRGBWAUPT]/)) return false; // a device
  switch (kind) {
    case 'movement':
      return has(/[PT]/);
    case 'color': {
      if (has(/[RGBWAU]/)) return true;
      const type =
        light.type == null ? undefined : plan.types.find((item) => item.id === light.type);
      return !!type?.channels.some((channel) => channel.ranges?.some((range) => range.color));
    }
    default:
      return has(/[DRGBWAU]/);
  }
}

/** The lights of the plan an effect works on: those of its group, or those it names, that are still there. */
export function effectLights(
  effect: Effect,
  plan: Pick<StagePlan, 'lights' | 'groups'>,
): StageLight[] {
  const ids =
    effect.group != null
      ? (plan.groups.find((group) => group.id === effect.group)?.lights ?? [])
      : effect.lights;
  return plan.lights.filter((light) => ids.includes(light.id));
}

/** The live speed fader: 0 to this many places from the slowest to the fastest speed, evenly in octaves. */
export const SPEED_PLACES = 1000;

/** Where a speed (BPM) stands on the live speed fader, 0 to SPEED_PLACES: twice as fast is always the same way further. */
export function speedPlace(bpm: number): number {
  const kept = Math.min(MAX_EFFECT_SPEED, Math.max(MIN_EFFECT_SPEED, bpm));
  return Math.round(
    (Math.log(kept / MIN_EFFECT_SPEED) / Math.log(MAX_EFFECT_SPEED / MIN_EFFECT_SPEED)) *
      SPEED_PLACES,
  );
}

/** The speed (BPM) at a place of the live speed fader, to one decimal; whole numbers from 10 BPM on. */
export function speedAt(place: number): number {
  const share = Math.min(SPEED_PLACES, Math.max(0, place)) / SPEED_PLACES;
  const bpm = MIN_EFFECT_SPEED * Math.pow(MAX_EFFECT_SPEED / MIN_EFFECT_SPEED, share);
  return bpm >= 10 ? Math.round(bpm) : Math.round(bpm * 10) / 10;
}

/** A speed as people read it: "120 BPM", "2.5 BPM". */
export function speedText(bpm: number): string {
  return `${Number.isInteger(bpm) ? bpm : bpm.toFixed(1)} BPM`;
}

/**
 * How many times a second an effect can flash its lights at its speed: an intensity once a cycle,
 * a chase once for each of its colors, a pattern of bars or rings once for each that passes a
 * pixel. The Stage view never shows more than 3 flashes a second (WCAG 2.3.1): it uses this to mark
 * a faster effect and to slow its lights down on the screen. 0 for a movement, which flashes nothing.
 * An effect with layers flashes as often as its fastest layer, each at its share of the speed; a layer
 * that is switched off flashes nothing.
 */
export function flashesPerSecond(effect: Effect, bpm: number): number {
  return Math.max(
    effect.disabled && (effect.layers?.length ?? 0) > 0 ? 0 : flashesOf(effect, bpm),
    ...(effect.layers ?? [])
      .filter((layer) => !layer.disabled)
      .map((layer) => flashesOf(layer, bpm * (layer.speedFactor ?? 1))),
  );
}

function flashesOf(effect: Effect, bpm: number): number {
  const cycles = bpm / 60;
  switch (effect.kind) {
    case 'intensity':
      return effect.attribute ? 0 : cycles; // a zoom or a gobo does not flash on the screen
    case 'color':
      return effect.shape === 'chase'
        ? cycles * Math.max(2, effect.colors.length)
        : effect.shape === 'fade'
          ? cycles
          : 0;
    case 'pixel': {
      if (effect.shape === 'plasma' || effect.shape === 'rainbow') return 0; // colors that run, without flashes
      const colors = Math.max(1, effect.colors.length);
      switch (effect.shape) {
        case 'sparkle':
          return cycles;
        case 'wipe':
          return cycles * Math.max(2, colors); // each wipe changes a cell once
        case 'checker':
          return cycles * 2; // the squares change twice a cycle
        case 'rain':
          return cycles * 1.4; // a drop passes a cell once a cycle, at up to 1.4 times the pace
        case 'fire':
          return cycles * 4; // its flicker
        default: {
          const passing = 100 / Math.max(1, effect.size); // bars, rings, arms that pass a cell
          return cycles * passing;
        }
      }
    }
    default:
      return 0;
  }
}

/** A short sentence about an effect for its header and screen readers: "A movement (circle) on 4 lights at 15 BPM". */
export function effectSummary(effect: Effect, lights: number, bpm = effect.speed): string {
  const kind = kindLabel(effect.kind).toLowerCase();
  const on = lights === 1 ? '1 light' : `${lights} lights`;
  const moves = effect.attribute
    ? ` moving the ${attributeLabel(effect.attribute).toLowerCase()}`
    : '';
  return `${kind === 'intensity' ? 'An' : 'A'} ${kind} (${shapeLabel(effect.kind, effect.shape).toLowerCase()})${moves} on ${on} at ${speedText(bpm)}`;
}
