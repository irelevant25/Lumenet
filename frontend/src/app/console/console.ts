import type {
  ConsoleControl,
  ConsolePage,
  ConsolePlan,
  ConsoleSwatch,
  ConsoleTarget,
} from '../desk/hub-contract';
import { MAX_LEVEL, StagePlan } from '../desk/desk-types';
import { MAX_DECIBELS, MIN_DECIBELS, decibelsAt, placeOf } from '../sounds/sounds';
import {
  speedAt as effectSpeedAt,
  speedPlace as effectSpeedPlace,
  SPEED_PLACES,
} from '../effects/effect-shapes';
import {
  speedAt as sequenceSpeedAt,
  speedPosition as sequenceSpeedPosition,
  SPEED_POSITIONS,
} from '../sequences/speed';

export type {
  ConsoleClock,
  ConsoleControl,
  ConsolePage,
  ConsolePlan,
  ConsoleSwatch,
  ConsoleTarget,
} from '../desk/hub-contract';

/*
 * The console (the Console view): pages of controls on a grid of 16 by 10 squares, laid out by the
 * owner for playing a show live. The desk program keeps the plan with the project (ConsolePlan); what
 * a control does is the page's, through the desk's own memories, channels, groups, effects, sounds and
 * keys. Here: the grid, new controls, what a control drives as the page names it, and the scales of
 * the faders it can move.
 */

/** The squares of a page across, and from top to bottom. */
export const COLUMNS = 16;
export const ROWS = 10;
/** The most pages a console can have. */
export const MAX_PAGES = 32;
/** The most faders of one slider, and the most rows of a matrix. */
export const MAX_FADERS = 16;
/** The most colors of a matrix: one square of each row is its name. */
export const MAX_COLORS = COLUMNS - 1;
/** The longest label, group name and page name. */
export const MAX_LABEL = 24;
/** How long a new countdown runs: 45 minutes, a set. */
export const DEFAULT_SECONDS = 45 * 60;
/** What a clock shows of the time: "h" hours, "m" minutes, "s" seconds; all three at first. */
export const ALL_UNITS = 'hms';

export type ControlKind = ConsoleControl['kind'];
export type TargetKind = ConsoleTarget['kind'];

/** A console without pages: what a project without one has. */
export const EMPTY_CONSOLE: ConsolePlan = { pages: [], groups: [] };

/** The most groups of buttons a console can have. */
export const MAX_GROUPS = 64;

/** The kinds of controls, as the + of the Console view offers them, with the squares a new one takes. */
export const CONTROL_KINDS: readonly {
  kind: ControlKind;
  name: string;
  width: number;
  height: number;
}[] = [
  { kind: 'button', name: 'Button', width: 1, height: 1 },
  { kind: 'matrix', name: 'Button matrix', width: 4, height: 2 },
  { kind: 'slider', name: 'Slider', width: 1, height: 3 },
  { kind: 'slider', name: 'Slider matrix', width: 4, height: 3 },
  { kind: 'knob', name: 'Knob', width: 2, height: 2 },
  { kind: 'pad', name: 'XY pad', width: 3, height: 3 },
  { kind: 'clock', name: 'Clock', width: 3, height: 1 },
  { kind: 'label', name: 'Label', width: 3, height: 1 },
  { kind: 'music', name: 'Sound to light', width: 3, height: 2 },
];

/** What the settings window calls a kind. */
export const KIND_NAMES: Readonly<Record<ControlKind, string>> = {
  button: 'Button',
  matrix: 'Button matrix',
  slider: 'Slider',
  knob: 'Knob',
  pad: 'XY pad',
  clock: 'Clock',
  label: 'Label',
  music: 'Sound to light',
};

/** The colors of a new matrix, and those its + adds after them. */
export const DEFAULT_SWATCHES: readonly ConsoleSwatch[] = [
  { name: 'Red', color: '#ff0000' },
  { name: 'Amber', color: '#ffa000' },
  { name: 'White', color: '#ffffff' },
  { name: 'Cyan', color: '#00ffff' },
  { name: 'Blue', color: '#0000ff' },
  { name: 'Magenta', color: '#ff00ff' },
  { name: 'Green', color: '#00ff00' },
  { name: 'Yellow', color: '#ffff00' },
  { name: 'Violet', color: '#8000ff' },
  { name: 'Orange', color: '#ff5000' },
  { name: 'Pink', color: '#ff6090' },
  { name: 'Lime', color: '#a0ff00' },
  { name: 'Teal', color: '#00ff90' },
  { name: 'Lavender', color: '#b090ff' },
  { name: 'Warm white', color: '#ffd8a0' },
];

/**
 * The keys of the desk a button can press (desk-actions.ts), with what its key says when it has no
 * label of its own, in the order the settings window lists them.
 */
export const KEY_TARGETS: readonly { key: string; name: string; word: string }[] = [
  { key: 'stack.play', name: 'GO', word: 'GO' },
  { key: 'stack.previous', name: 'Back', word: 'Back' },
  { key: 'stack.pause', name: 'Pause', word: 'Pause' },
  { key: 'stack.next', name: 'Next', word: 'Next' },
  { key: 'stack.live', name: 'Stack (live)', word: 'Stack' },
  { key: 'master.blackout', name: 'Black out', word: 'Black out' },
  { key: 'master.clear', name: 'Clear', word: 'Clear' },
  { key: 'master.solo', name: 'Solo up', word: 'Solo up' },
  { key: 'master.solo-down', name: 'Solo down', word: 'Solo down' },
  { key: 'master.rate', name: 'Rate', word: 'Rate' },
  { key: 'master.tempo', name: 'Tempo (tap)', word: 'Tempo' },
  { key: 'sound.mute', name: 'Mute', word: 'Mute' },
  { key: 'sound.listen', name: 'Listen', word: 'Listen' },
  { key: 'sound.light', name: 'Sound to light', word: 'Sound to light' },
];

/** What a button can drive, as the settings window lists it. */
export const BUTTON_TARGETS: readonly { kind: TargetKind; name: string }[] = [
  { kind: 'memory', name: 'Memory' },
  { kind: 'channel', name: 'Channel' },
  { kind: 'group', name: 'Group of lights' },
  { kind: 'fixture', name: 'Light' },
  { kind: 'effect', name: 'Effect' },
  { kind: 'sound', name: 'Sound' },
  { kind: 'key', name: 'Key of the desk' },
  { kind: 'page', name: 'Page of the console' },
];

/** What a slider or a knob can move, as the settings window lists it. */
export const FADER_TARGETS: readonly { kind: TargetKind; name: string }[] = [
  { kind: 'memory', name: 'Memory' },
  { kind: 'channel', name: 'Channel' },
  { kind: 'group', name: 'Group of lights' },
  { kind: 'fixture', name: 'Light' },
  { kind: 'effect', name: 'Effect (how much)' },
  { kind: 'effect-speed', name: 'Effect speed' },
  { kind: 'effect-size', name: 'Effect size' },
  { kind: 'effect-spread', name: 'Effect spread' },
  { kind: 'sequence', name: 'Sequence speed' },
  { kind: 'sound', name: 'Sound' },
  { kind: 'master', name: 'Master' },
  { kind: 'rate', name: 'Rate (tempo)' },
  { kind: 'sound-volume', name: 'Sound volume' },
];

/** What a matrix row and a pad play: a group of lights, or one light. */
export const LIGHT_TARGETS: readonly { kind: TargetKind; name: string }[] = [
  { kind: 'group', name: 'Group of lights' },
  { kind: 'fixture', name: 'Light' },
];

/** The kinds of targets that have no number. */
export const UNNUMBERED: ReadonlySet<TargetKind> = new Set<TargetKind>([
  'master',
  'rate',
  'sound-volume',
  'key',
]);

/** A target as the desk program wants it: with its key and its level, a number of 0 where it has none. */
export function target(
  kind: TargetKind,
  number = 1,
  more: Partial<ConsoleTarget> = {},
): ConsoleTarget {
  return { kind, number: UNNUMBERED.has(kind) ? 0 : number, key: '', value: MAX_LEVEL, ...more };
}

// ---------------------------------------------------------------- the grid

/** A place on the grid: the top left square (from 1) and the squares across and down. */
export interface Place {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

/** True when the two places share a square. */
export function overlaps(a: Place, b: Place): boolean {
  return a.x < b.x + b.width && b.x < a.x + a.width && a.y < b.y + b.height && b.y < a.y + a.height;
}

/** True when the place lies on the page and on no control of it but the one with `except` as its number. */
export function fits(page: ConsolePage, place: Place, except: number | null = null): boolean {
  if (place.x < 1 || place.y < 1 || place.width < 1 || place.height < 1) return false;
  if (place.x + place.width - 1 > COLUMNS || place.y + place.height - 1 > ROWS) return false;
  return !page.controls.some((control) => control.id !== except && overlaps(control, place));
}

/** The first place of this size with room on the page, row by row from the top left; null for none. */
export function freeSpot(
  page: ConsolePage,
  width: number,
  height: number,
): { x: number; y: number } | null {
  for (let y = 1; y + height - 1 <= ROWS; y++)
    for (let x = 1; x + width - 1 <= COLUMNS; x++)
      if (fits(page, { x, y, width, height })) return { x, y };
  return null;
}

/** A number for a new control that no control of the console has. */
export function nextControlId(plan: ConsolePlan): number {
  return (
    Math.max(0, ...plan.pages.flatMap((page) => page.controls.map((control) => control.id))) + 1
  );
}

/** The control with this number, and the index of its page; null when there is none. */
export function findControl(
  plan: ConsolePlan,
  id: number,
): { control: ConsoleControl; page: number } | null {
  for (let page = 0; page < plan.pages.length; page++) {
    const control = plan.pages[page].controls.find((item) => item.id === id);
    if (control) return { control, page };
  }
  return null;
}

/** The plan with one control put in place of the one with its number. */
export function withControl(plan: ConsolePlan, control: ConsoleControl): ConsolePlan {
  return {
    ...plan,
    pages: plan.pages.map((page) => ({
      ...page,
      controls: page.controls.map((item) => (item.id === control.id ? control : item)),
    })),
  };
}

/** The plan without the control with this number. */
export function withoutControl(plan: ConsolePlan, id: number): ConsolePlan {
  return {
    ...plan,
    pages: plan.pages.map((page) => ({
      ...page,
      controls: page.controls.filter((item) => item.id !== id),
    })),
  };
}

/** The plan with a control added to a page. */
export function withAdded(
  plan: ConsolePlan,
  pageIndex: number,
  control: ConsoleControl,
): ConsolePlan {
  return {
    ...plan,
    pages: plan.pages.map((page, index) =>
      index === pageIndex ? { ...page, controls: [...page.controls, control] } : page,
    ),
  };
}

// ---------------------------------------------------------------- groups of buttons

/**
 * The groups of buttons, in the order the console lists them: those of its list, then any a control
 * names that the list lacks (a console from a desk program of before the list).
 */
export function groupsOf(plan: ConsolePlan): string[] {
  const groups = [...(plan.groups ?? [])];
  for (const page of plan.pages)
    for (const control of page.controls)
      if (control.group !== '' && !groups.includes(control.group)) groups.push(control.group);
  return groups;
}

/**
 * Why a name cannot be that of a group, in words; null when it can. `except` is the group being
 * renamed: it may keep its own name.
 */
export function groupNameProblem(
  plan: ConsolePlan,
  name: string,
  except: string | null = null,
): string | null {
  const kept = name.trim();
  if (kept === '') return 'A group needs a name.';
  if (kept.length > MAX_LABEL) return `A name has ${MAX_LABEL} characters at most.`;
  if (kept !== except && groupsOf(plan).includes(kept)) return `There is a group "${kept}" already.`;
  return null;
}

/** The plan with a new group at the end of its list. */
export function withGroup(plan: ConsolePlan, name: string): ConsolePlan {
  return { ...plan, groups: [...groupsOf(plan), name.trim()] };
}

/** The plan with a group renamed, in its list and in every control that is in it. */
export function withGroupRenamed(plan: ConsolePlan, from: string, to: string): ConsolePlan {
  const name = to.trim();
  return {
    pages: plan.pages.map((page) => ({
      ...page,
      controls: page.controls.map((control) =>
        control.group === from ? { ...control, group: name } : control,
      ),
    })),
    groups: groupsOf(plan).map((group) => (group === from ? name : group)),
  };
}

/** The plan without a group: its buttons and clocks are in none any more. */
export function withoutGroup(plan: ConsolePlan, name: string): ConsolePlan {
  return {
    pages: plan.pages.map((page) => ({
      ...page,
      controls: page.controls.map((control) =>
        control.group === name ? { ...control, group: '' } : control,
      ),
    })),
    groups: groupsOf(plan).filter((group) => group !== name),
  };
}

/**
 * A new control of a kind, at a place: what it drives at first is something the project has (the
 * first group of lights for a matrix or a pad, memory 1 for a button and a slider, the master for a
 * knob), which its settings window changes.
 */
export function newControl(
  kind: ControlKind,
  id: number,
  place: Place,
  stage: Pick<StagePlan, 'groups'>,
): ConsoleControl {
  const firstGroup = stage.groups[0]?.id ?? 0;
  const base: ConsoleControl = {
    id,
    kind,
    ...place,
    label: '',
    color: '',
    mode: 'toggle',
    every: 1,
    music: 0,
    input: '',
    tempo: true,
    bars: 3,
    group: '',
    targets: [],
    colors: [],
    show: 'time',
    seconds: DEFAULT_SECONDS,
    click: true,
    hold: true,
    size: 'medium',
    units: ALL_UNITS,
  };
  switch (kind) {
    case 'button':
      return { ...base, targets: [target('memory', 1)] };
    case 'slider':
      return {
        ...base,
        targets: Array.from({ length: Math.max(1, place.width) }, (_, index) =>
          target('memory', index + 1),
        ),
      };
    case 'knob':
      return { ...base, targets: [target('master')] };
    case 'pad':
      return { ...base, targets: [target('group', firstGroup)] };
    case 'matrix': {
      const rows = Math.max(1, place.height);
      const groups = stage.groups.slice(0, rows).map((group) => group.id);
      return {
        ...base,
        targets: Array.from({ length: rows }, (_, index) => target('group', groups[index] ?? 0)),
        colors: DEFAULT_SWATCHES.slice(0, Math.max(1, place.width - 1)),
      };
    }
    case 'label':
      return { ...base, label: 'Label' };
    default:
      return base;
  }
}

/** The place of a matrix with this many rows and colors: a square for each row's name, then the colors. */
export function matrixPlace(control: Place, rows: number, colors: number): Place {
  return { x: control.x, y: control.y, width: colors + 1, height: rows };
}

/**
 * Whether the faders of a slider stand up (side by side across it) or lie (one under the other):
 * they stand while each has at least as much room down as across.
 */
export function slidersStand(control: Place, faders: number): boolean {
  return control.height * Math.max(1, faders) >= control.width;
}

// ---------------------------------------------------------------- what a control drives

/** The name MIDI and a shortcut give a button: "console.12"; a key of a matrix: "console.12.2.3" (row and column from 1). */
export function consoleKey(id: number, row?: number, column?: number): string {
  return row === undefined || column === undefined
    ? `console.${id}`
    : `console.${id}.${row}.${column}`;
}

/** The parts of a console key's name, or null for a name that is none. */
export function parseConsoleKey(
  name: string,
): { id: number; row: number | null; column: number | null } | null {
  const found = /^console\.(\d+)(?:\.(\d+)\.(\d+))?$/.exec(name);
  if (!found) return null;
  return {
    id: Number(found[1]),
    row: found[2] === undefined ? null : Number(found[2]),
    column: found[3] === undefined ? null : Number(found[3]),
  };
}

/**
 * The name MIDI and OSC give a fader of the console: "fader.console.12.3" for fader 3 of slider 12;
 * a knob's is its fader 1, a pad's pan 1 and its tilt 2. It belongs to the control: what the fader
 * moves can change, and the controller then moves that.
 */
export function consoleFaderName(id: number, part: number): string {
  return `fader.console.${id}.${part}`;
}

/** The control and the part of a fader of the console's name, or null for a name that is none. */
export function parseConsoleFader(name: string): { id: number; part: number } | null {
  const found = /^fader\.console\.(\d+)\.(\d+)$/.exec(name);
  return found ? { id: Number(found[1]), part: Number(found[2]) } : null;
}

/** The tone a control has when it has no color of its own: that of what it drives, as on the desk. */
export function toneOf(target: ConsoleTarget | undefined, sequence = false): string {
  switch (target?.kind) {
    case 'memory':
      return sequence ? 'sequence' : 'memory';
    case 'channel':
    case 'group':
    case 'fixture':
      return 'channel';
    case 'effect':
    case 'effect-speed':
    case 'effect-size':
    case 'effect-spread':
      return 'effect';
    case 'sound':
    case 'sound-volume':
      return 'sound';
    case 'sequence':
      return 'sequence';
    case 'key':
      return keyTone(target.key);
    case 'master':
    case 'rate':
    case 'page':
      return 'system';
    default:
      return 'white';
  }
}

// The color a key of the desk has on the desk itself (key-colors.ts names them).
function keyTone(key: string): string {
  const tones: Record<string, string> = {
    'stack.play': 'play',
    'stack.previous': 'prev',
    'stack.pause': 'pause',
    'stack.next': 'next',
    'stack.live': 'stack',
    'master.blackout': 'blackout',
    'master.clear': 'clear',
    'master.solo': 'solo',
    'master.solo-down': 'solo-down',
    'master.rate': 'rate',
    'master.tempo': 'tempo',
    'sound.mute': 'mute',
    'sound.listen': 'listen',
  };
  return tones[key] ?? 'system';
}

// ---------------------------------------------------------------- the scales of the faders

/**
 * Where a fader of the console stands for a value of the desk, 0 to 255, as the desk's own faders
 * have it: a level is itself; the rate 30 to 300 BPM; a sequence's speed with 1x in the middle; an
 * effect's speed in octaves; its size and spread, an effect's and a sound's fader in per cent; the
 * volume in decibels, the gain the place squared.
 */
export function placeOfValue(kind: TargetKind, value: number): number {
  const share = (() => {
    switch (kind) {
      case 'rate':
        return (value - 30) / 270;
      case 'sequence':
        return sequenceSpeedPosition(value) / SPEED_POSITIONS;
      case 'effect-speed':
        return effectSpeedPlace(value) / SPEED_PLACES;
      case 'effect':
      case 'sound':
      case 'effect-size':
      case 'effect-spread':
        return value / 100;
      case 'sound-volume':
        return placeOf(value) / MAX_LEVEL;
      default:
        return value / MAX_LEVEL;
    }
  })();
  return Math.round(Math.min(1, Math.max(0, share)) * MAX_LEVEL);
}

/** The value of the desk at a place of a fader of the console, 0 to 255: the other way round. */
export function valueAtPlace(kind: TargetKind, place: number): number {
  const kept = Math.min(MAX_LEVEL, Math.max(0, Math.round(place)));
  const share = kept / MAX_LEVEL;
  switch (kind) {
    case 'rate':
      return Math.round(30 + share * 270);
    case 'sequence':
      return sequenceSpeedAt(Math.round(share * SPEED_POSITIONS));
    case 'effect-speed':
      return effectSpeedAt(Math.round(share * SPEED_PLACES));
    case 'effect':
    case 'sound':
      return Math.round(share * 1000) / 10;
    case 'effect-size':
    case 'effect-spread':
      return Math.round(share * 100);
    case 'sound-volume':
      return Math.min(MAX_DECIBELS, Math.max(MIN_DECIBELS, decibelsAt(kept)));
    default:
      return kept;
  }
}

/** A value of the desk as a fader of the console shows it: "255", "120 BPM", "1.50×", "-12 dB", "80%". */
export function valueText(kind: TargetKind, value: number): string {
  switch (kind) {
    case 'rate':
      return `${Math.round(value)} BPM`;
    case 'sequence':
      return `${value.toFixed(2)}×`;
    case 'effect-speed':
      return `${Number.isInteger(value) ? value : value.toFixed(1)} BPM`;
    case 'effect':
    case 'sound':
    case 'effect-size':
    case 'effect-spread':
      return `${Math.round(value)}%`;
    case 'sound-volume':
      return value <= MIN_DECIBELS ? '-∞ dB' : `${Math.round(value)} dB`;
    default:
      return String(Math.round(value));
  }
}

// ---------------------------------------------------------------- colors

/** True when a light's mix of red, green and blue is the color of a swatch: the same hue, brightness aside. */
export function sameColor(mix: readonly [number, number, number] | null, hex: string): boolean {
  if (!mix) return false;
  const wanted = rgbOf(hex);
  const top = Math.max(...mix);
  const wantedTop = Math.max(...wanted);
  if (top <= 0 || wantedTop <= 0) return false;
  return mix.every((value, index) => Math.abs(value / top - wanted[index] / wantedTop) <= 0.18);
}

function rgbOf(hex: string): [number, number, number] {
  const value = Number.parseInt(hex.slice(1), 16);
  return [(value >> 16) & 255, (value >> 8) & 255, value & 255];
}

// ---------------------------------------------------------------- clocks


/**
 * A length of time as a clock shows it, in the units it shows: "00:02:41" in hours, minutes and
 * seconds. The first unit counts all of it ("62:05" in minutes and seconds); a unit left out at the
 * end is left out of the count ("01:02" in hours and minutes).
 */
export function clockText(seconds: number, units: string = ALL_UNITS): string {
  const whole = Math.max(0, Math.floor(seconds));
  const sizes: Record<string, number> = { h: 3600, m: 60, s: 1 };
  const shown = [...ALL_UNITS].filter((unit) => units.includes(unit));
  if (shown.length === 0) shown.push('s');
  return shown
    .map((unit, index) => {
      // the first counts all of it, each after it what is left over from the one before
      const of = index === 0 ? whole : whole % sizes[shown[index - 1]];
      return String(Math.floor(of / sizes[unit])).padStart(2, '0');
    })
    .join(':');
}

/** The time of day as a clock shows it, in the units it shows: "20:43:12", or "20:43" without seconds. */
export function timeOfDayText(time: Date, units: string = ALL_UNITS): string {
  const parts: Record<string, number> = {
    h: time.getHours(),
    m: time.getMinutes(),
    s: time.getSeconds(),
  };
  const shown = [...ALL_UNITS].filter((unit) => units.includes(unit));
  return (shown.length > 0 ? shown : ['h', 'm'])
    .map((unit) => String(parts[unit]).padStart(2, '0'))
    .join(':');
}

/** What a clock that does not run shows: a dash for each digit, "--:--:--". */
export function noClockText(units: string = ALL_UNITS): string {
  const count = [...ALL_UNITS].filter((unit) => units.includes(unit)).length || 1;
  return Array.from({ length: count }, () => '--').join(':');
}
