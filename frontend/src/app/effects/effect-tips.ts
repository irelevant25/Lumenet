import { EffectAttribute, EffectKind } from './effects';

/**
 * What each field of the effect editor and each live value is for: the tooltip of its name and of the
 * field itself, in the words of the manual (Effects). A line break starts a new line of the tooltip.
 */
export const EFFECT_TIPS = {
  addLayer:
    'Adds a layer: a shape of its own on lights of its own, which plays with the effect. Up to 3 besides the effect itself.',
  disabled:
    'Keeps the layer as it is, but it gives nothing while the effect plays. The preview still shows it.',
  name: 'The name under the key of the effect.',
  shape:
    'What it does in each cycle: the path of a movement, the wave of an intensity, how the colors go, the pattern. Flicker, smooth random, a random movement, sparkle, plasma, fire and rain take new values every cycle: the preview repeats one round of them.',
  attribute:
    'What the wave moves: the brightness, or a channel of the lights (the zoom, the gobo wheel, the strobe and others). Only the lights that have that channel take part.',
  range: 'Where the bottom and the top of the wave put the channel, in per cent.',
  lights:
    'The lights it works on: these, chosen in the list (it has only the lights that can do what the effect does), or the lights of a group.',
  speed:
    'Cycles a minute, 0.5 to 600: 60 is one cycle a second. While Rate is lit, the effect runs at this times the tempo over 120.',
  speedFactor: "How fast this layer runs: a quarter of the effect's speed to 4 times it.",
  layerOneSpeed:
    "Layer 1 runs at the effect's speed (Speed over the layers); the other layers at a share of it.",
  width: 'How wide the movement is, as a share of its size.',
  height: 'How high the movement is, as a share of its size.',
  rotation: 'Turns the movement clockwise, in degrees.',
  swings: 'How many times the pan and the tilt each swing in one cycle.',
  points:
    'The points the heads go round: press the square for a point, drag one to move it, double-click it to take it out.',
  smooth: 'Goes round the points in a smooth curve instead of in straight lines.',
  spread:
    'How the lights run apart: 0 % all together, 100 % spread evenly over one cycle, as a chase.',
  order:
    'The order the lights run in: by address, from the left of the stage, from the middle outwards (lights as far out go together), or at random.',
  blocks: 'Lights next to each other in the order that move as one: 2 makes pairs.',
  wings:
    'Splits the lights into parts, every second one the other way round: 2 runs from both ends to the middle, or out from it.',
  direction: 'Forward, or back: the other way through the lights, the other way round a circle.',
  run: 'In a loop, or there and back: a cycle forward, the next one backward. Each layer goes there and back over its own cycles.',
  times:
    'How many cycles it runs; then it stays at the end of its last one until it is stopped. 0: for ever.',
  offset:
    'How far into its cycle it starts: of two effects at the same speed, one starting at 50 % runs half a cycle after the other. Each layer starts by its own.',
  follows:
    'What of the sound changes it: the loudness, the bass, the middles, the highs, or the beat (a flash on each beat, gone in about a third of a second). Rate does not move the beat. Nothing: it plays by itself.',
  input: 'The sound it hears: an input of the PC, or what the PC plays on an output.',
  changes: 'What the sound changes: its level, its size or its spread (a pattern has no spread).',
  depth:
    'How much the sound changes: at 100 from nothing at silence to all of it at the loudest; at 50 half of it stays and the sound gives the other half.',
  fades:
    'The seconds the key takes to bring the fader from zero up to full (In) and back to zero (Out).',
  fadeIn: 'The seconds the key takes to bring the fader from zero up to full.',
  fadeOut: 'The seconds the key takes to bring the fader back to zero.',
  pulse: 'How long the pulse is on, as a share of each cycle.',
  bars: 'How wide each bar is, as a share of the bar and the gap after it.',
  line: 'The angle of the line: 0 pans only, 90 tilts only.',
  angle:
    'Which way it runs over the stage plan: 0 to the right, 90 to the front, 180 to the left, 270 to the back. Fire rises this way from where its lights start: on one row of lights, turn it along the row.',
  center:
    'Its own: the heads go around a pan and a tilt of their own, in per cent of their range; a press or a drag on the preview moves it. Otherwise they go around where each head points.',
  point:
    'A point: it starts from a point of the plan of its own, in squares from the left and from the back of the stage, not from the middle of its lights.',
  colors: 'The colors it goes through, in this order. Without any, red and blue.',
  pixelColors:
    'Bars and rings take the colors in turn but the last, which lies between them (with one color, on black). A gradient, plasma, a wipe, a checker, a spiral and fire go through all of them; sparkles and drops each take one.',
  random: 'Another random order of the lights, and other random shapes.',
  live: "The speed, size and spread of this run of the effect, with all its layers. They change this run only, not the effect, also while the stack is live: ↺ takes the effect's own again, Keep stores these in the effect.",
  liveSpeed:
    'How fast this run goes. It changes this run only, not the effect, also while the stack is live. Twice as fast is always the same way further.',
  liveSize:
    "How big this run is; the sizes of the layers go with it, in proportion to the effect's own. It changes this run only, not the effect.",
  liveSpread:
    "How far apart the lights run in this run; the spreads of the layers go with it, in proportion to the effect's own. It changes this run only, not the effect.",
  noSpread: 'A pattern lies on the stage plan: it has no spread.',
  reset: "The effect's own speed, size and spread again.",
  keep: 'Stores these speed, size and spread in the effect.',
} as const;

/** What the kinds do: the tooltip of Kind, with what the kind shown does under it. */
const KINDS: Readonly<Record<EffectKind, string>> = {
  movement:
    'A movement moves each head around where it points, or around a center of its own. Pan and tilt only: the brightness it leaves to the rest. Its fader makes it smaller.',
  intensity:
    'An intensity lets its lights rise and fall, or moves a channel of them such as the zoom (Moves). A light gives the higher of the effect and the rest.',
  color:
    "A color takes over the color of its lights: its fader goes from the rest's color to the effect's. A light nothing else lights it lights itself, as bright as its fader; a lit light keeps its brightness.",
  pixel:
    'A pattern lies on the stage plan and runs over the cells of its lights by where they are: it lights them itself, and where it is black they stay as the rest has them.',
};

export function kindTip(kind: EffectKind): string {
  return `Movement moves heads, intensity the brightness, color the color, pixel a pattern over the cells of the lights.\n\n${KINDS[kind]}`;
}

/** What Size does for each kind. */
export function sizeTip(kind: EffectKind, attribute: EffectAttribute = ''): string {
  if (kind === 'intensity' && attribute !== '')
    return 'How deep the wave goes, between its lowest and highest.';
  switch (kind) {
    case 'movement':
      return "How big the movement is, as a share of each head's own range: 10 % of a pan of 540° is 54°.";
    case 'intensity':
      return 'How deep the wave goes: 100 from dark to full, 20 from 80 % to full.';
    case 'color':
      return 'How deep the colors are: 100 full colors, 0 white.';
    case 'pixel':
      return 'How big the pattern is, as a share of the lights it covers. For sparkle how many cells flash, for a wipe how soft its edge is, for a checker how big a square is, for fire how high the flames go, for rain how long the drops are.';
  }
}

/** How each kind mixes as usual, and what the other ways do. */
export function blendTip(kind: EffectKind, attribute: EffectAttribute = ''): string {
  if (kind === 'movement')
    return 'As usual: around where the head points, or around a center of its own; of two movements, the one started last takes each axis it uses.\nAdds: it goes on from where the head is taken already, by the rest or by the movements that mix as usual: a small fast circle on a big slow one.';
  if (attribute !== '')
    return 'As usual: as far as its fader is up, it takes the channel over from the rest.\nAdds: it swings the channel around where the rest puts it, as far as its lowest and highest are apart.';
  const usual: Readonly<Record<Exclude<EffectKind, 'movement'>, string>> = {
    intensity:
      'a light gives the higher of the effect and the rest; a light or a cell without a color comes up white (to dim a pattern, let the intensity mask)',
    color: 'it takes over the color',
    pixel:
      'it paints over: it lights the cells itself, and where it is black they stay as the rest has them',
  };
  return `As usual: ${usual[kind]}.\nAdds: it puts its light on what is there (red and green make yellow).\nMasks: it lets through only as much as it gives (white keeps, black takes out).\nSubtracts: it takes its light away (red out of white leaves cyan).\nOne that adds, masks or subtracts acts after the rest and the effects that mix as usual.`;
}
