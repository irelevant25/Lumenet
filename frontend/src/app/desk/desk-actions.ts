import type { DeskStore } from './desk-store';
import {
  CHANNEL_INDEPENDENT_COUNT,
  MAX_CHANNELS,
  MAX_UNIVERSES,
  MEMORY_COUNT,
  MEMORY_INDEPENDENT_COUNT,
  UNIVERSE_SIZE,
} from './desk-types';
import { EFFECT_INDEPENDENT_COUNT, MAX_EFFECTS } from '../effects/effects';
import type { FunctionName } from './function-mode';
import { MAX_SOUNDS, SOUND_INDEPENDENT_COUNT } from '../sounds/sounds';
import { universeStart } from './universes';
import type { StagePlan } from './desk-types';
import { consoleKey, ConsolePlan, findControl, parseConsoleKey } from '../console/console';

/** What an action needs when its key is not on the view that is shown. */
export interface ActionContext {
  readonly store: DeskStore;
  /** Goes to a view, like "/stack". */
  readonly navigate: (url: string) => void;
}

/**
 * A key of the desk that a keyboard shortcut can press. Its element on the page carries its
 * name as `data-action`: a shortcut presses that element when it is there, exactly as a click
 * would. When it is not (another view, another page of faders), `run` does what the key does;
 * a key without `run` works only where it is.
 */
export interface DeskAction {
  readonly id: string;
  readonly group: ActionGroup;
  /** What the list of the Keyboard panel calls it, like "Play" or "Channel key 5". */
  readonly label: string;
  readonly run: ((context: ActionContext) => void) | null;
  /**
   * For a key that holds its fader while a solo is lit (under a fader, or of the independents): what holding
   * it down (true) and letting it go (false) does. Its shortcut then does the same while it is held.
   */
  readonly hold?: (context: ActionContext, down: boolean) => void;
  /**
   * For a key that holds what it drives while it is held, whatever the solo (a button of the console
   * that flashes): its shortcut and a key of a MIDI controller then hold it, as `hold` says.
   */
  readonly momentary?: (store: DeskStore) => boolean;
}

/** The kinds of keys of the Keyboard panel, in their order. */
export const ACTION_GROUPS = [
  'Views',
  'Project and LAN',
  'Master',
  'General',
  'Sound',
  'Stack',
  'Record',
  'Sequences view',
  'Effects view',
  'Stage view',
  'Notes view',
  'Independents',
  'Channel pages',
  'Memory pages',
  'Effect pages',
  'Sound pages',
  'Channel keys',
  'Memory keys',
  'Effect keys',
  'Sound keys',
  'Console keys',
] as const;

export type ActionGroup = (typeof ACTION_GROUPS)[number];

/**
 * The most page keys there can be: with 8 channels on a page, 64 pages of channels in a universe
 * (the page keys are those of the universe shown), and with pages of 4 memories 128 of memories (lists
 * show those of the memories a device shows, Settings). A channel size of 8 in four rows makes pages
 * of 2 memories, effects or sounds: the pages beyond these have their keys on the page, and Next and
 * Previous, but no shortcut of their own.
 */
export const MAX_CHANNEL_PAGES = UNIVERSE_SIZE / 8;
export const MAX_MEMORY_PAGES = MEMORY_COUNT / 4;
/** With 4 effects on a page (a channel size of 8 in two rows), 128 pages of effects. */
export const MAX_EFFECT_PAGES = MAX_EFFECTS / 4;
/** The same for sounds. */
export const MAX_SOUND_PAGES = MAX_SOUNDS / 4;

const RECORD_KEYS: readonly { function: FunctionName; label: string }[] = [
  { function: 'save', label: 'Save mem' },
  { function: 'edit', label: 'Edit mem' },
  { function: 'record', label: 'Rec seq' },
  { function: 'copy', label: 'Copy' },
  { function: 'delete', label: 'Del' },
];

/** Every key of the desk that can have a shortcut, group by group. */
export const DESK_ACTIONS: readonly DeskAction[] = [
  view('main', 'Main view', '/'),
  view('console', 'Console view', '/console'),
  view('memories', 'Memories view', '/memories'),
  view('sequences', 'Sequences view', '/sequences'),
  view('effects', 'Effects view', '/effects'),
  view('sounds', 'Sounds view', '/sounds'),
  view('stack', 'Stack view', '/stack'),
  view('stage', 'Stage view', '/stage'),
  view('fixtures', 'Fixtures view', '/fixtures'),
  view('notes', 'Notes view', '/notes'),
  // MIDI was a view until 2026-11-28: its key (and a shortcut kept for it) opens its tab of Settings now
  view('midi', 'MIDI (in Settings)', '/settings#midi'),
  view('settings', 'Settings view', '/settings'),

  { id: 'project.undo', group: 'Project and LAN', label: 'Undo', run: ({ store }) => store.undo() },
  { id: 'project.redo', group: 'Project and LAN', label: 'Redo', run: ({ store }) => store.redo() },
  { id: 'project.new', group: 'Project and LAN', label: 'New project', run: null },
  { id: 'project.save', group: 'Project and LAN', label: 'Save project', run: null },
  { id: 'project.load', group: 'Project and LAN', label: 'Load project', run: null },
  { id: 'project.import', group: 'Project and LAN', label: 'Import', run: null },
  { id: 'project.export', group: 'Project and LAN', label: 'Export', run: null },
  {
    id: 'lan',
    group: 'Project and LAN',
    label: 'LAN',
    run: ({ store }) => store.setLan(!store.lan()?.on),
  },
  // the outputs had a window of their own until 2026-11-24: the shortcut leads to their part of Settings
  { id: 'boxes', group: 'Project and LAN', label: 'Outputs (in Settings)', run: ({ navigate }) => navigate('/settings#outputs') },

  // Clear, Solo and Rate stood in the master section once: their names say so, and the shortcuts
  // that projects keep under these names go on working.
  { id: 'master.blackout', group: 'Master', label: 'Blackout', run: ({ store }) => store.toggleBlackout() },
  { id: 'master.clear', group: 'General', label: 'Clear', run: ({ store }) => store.clear() },
  { id: 'master.solo', group: 'General', label: 'Solo up', run: ({ store }) => store.toggleSoloUp() },
  { id: 'master.solo-down', group: 'General', label: 'Solo down', run: ({ store }) => store.toggleSoloDown() },
  { id: 'master.rate', group: 'General', label: 'Rate', run: ({ store }) => store.toggleRate() },
  // tapped in time with the music; only while RATE is lit (the store sees to that)
  { id: 'master.tempo', group: 'General', label: 'Tempo (tap)', run: ({ store }) => store.tapTempo() },

  { id: 'sound.mute', group: 'Sound', label: 'Mute', run: ({ store }) => store.toggleSoundMute() },
  { id: 'sound.listen', group: 'Sound', label: 'Listen on the device to listen on', run: ({ store }) => store.toggleListen() },
  { id: 'sound.light', group: 'Sound', label: 'Sound to light (on and off)', run: ({ store }) => store.toggleSoundToLight() },

  {
    id: 'stack.live',
    group: 'Stack',
    label: 'Stack (live)',
    run: ({ store }) => {
      if (store.live() || store.stack().steps.length > 0) store.setStackLive(!store.live());
    },
  },
  liveOnly('stack.previous', 'Back', (store) => store.stackPrevious()),
  liveOnly('stack.play', 'GO', (store) => store.stackPlay()),
  liveOnly('stack.pause', 'Pause', (store) => store.stackPause()),
  liveOnly('stack.next', 'Next', (store) => store.stackNext()),
  { id: 'stack.add', group: 'Stack', label: 'Add cue (Stack view)', run: ({ store }) => store.addStackStepAtEnd() },
  // in a rehearsal with the music: GO stores the moment of the sound that plays into the cue it goes to
  { id: 'stack.learn', group: 'Stack', label: 'Learn (Stack view)', run: ({ store }) => store.toggleStackLearning() },

  ...RECORD_KEYS.map(
    (key): DeskAction => ({
      id: `record.${key.function}`,
      group: 'Record',
      label: key.label,
      run: ({ store }) => store.pressFunction(key.function),
    }),
  ),

  { id: 'sequence.once', group: 'Sequences view', label: 'Once', run: null },
  { id: 'sequence.loop', group: 'Sequences view', label: 'Loop', run: null },
  { id: 'sequence.random', group: 'Sequences view', label: 'Random', run: null },
  { id: 'sequence.add', group: 'Sequences view', label: 'Add step', run: null },
  { id: 'sequence.template', group: 'Sequences view', label: 'Template', run: null },
  { id: 'sequence.speed', group: 'Sequences view', label: 'Normal speed (1x)', run: null },

  // Keep and ↺ work on the effect the view shows.
  {
    id: 'effects.keep',
    group: 'Effects view',
    label: 'Keep (the live values in the effect)',
    run: ({ store }) => store.keepEffect(store.chosenEffect()),
  },
  {
    id: 'effects.reset',
    group: 'Effects view',
    label: '↺ (the effect\'s own values again)',
    run: ({ store }) => store.effectControl(store.chosenEffect(), 'reset'),
  },

  { id: 'stage.edit', group: 'Stage view', label: 'Edit (stage plan)', run: null },
  { id: 'stage.add', group: 'Stage view', label: 'Add light', run: null },
  { id: 'stage.stack', group: 'Stage view', label: 'Left panel (show or hide the stack)', run: null },
  { id: 'stage.panel', group: 'Stage view', label: 'Right panel (show or hide the light)', run: null },
  // (The Stage view's Clear is the Clear of General: master.clear.)
  { id: 'fixtures.group', group: 'Stage view', label: 'New group (Fixtures view)', run: null },

  { id: 'notes.edit', group: 'Notes view', label: 'Edit (notes)', run: null },

  { id: 'ind.edit', group: 'Independents', label: 'Edit (independents)', run: null },
  ...numbered(CHANNEL_INDEPENDENT_COUNT, (key) => ({
    id: `ind.channel.${key}`,
    group: 'Independents',
    label: `Channel key ${key} of the independents`,
    run: ({ store }) => store.toggleIndependent(key),
    hold: ({ store }, down) => store.holdIndependent('channel', key, down),
  })),
  ...numbered(MEMORY_INDEPENDENT_COUNT, (key) => ({
    id: `ind.memory.${key}`,
    group: 'Independents',
    label: `Memory key ${key} of the independents`,
    run: ({ store }) => store.toggleMemoryIndependent(key),
    hold: ({ store }, down) => store.holdIndependent('memory', key, down),
  })),
  ...numbered(EFFECT_INDEPENDENT_COUNT, (key) => ({
    id: `ind.effect.${key}`,
    group: 'Independents',
    label: `Effect key ${key} of the independents`,
    run: ({ store }) => store.toggleEffectIndependent(key),
  })),
  ...numbered(SOUND_INDEPENDENT_COUNT, (key) => ({
    id: `ind.sound.${key}`,
    group: 'Independents',
    label: `Sound key ${key} of the independents`,
    run: ({ store }) => store.toggleSoundIndependent(key),
  })),

  // The U keys above the channel faders, of a project with more than one universe.
  ...numbered(MAX_UNIVERSES, (universe) => ({
    id: `universe.${universe}`,
    group: 'Channel pages',
    label: `Universe ${universe} (U${universe})`,
    run: ({ store }) => store.showUniverse(universe),
  })),
  ...numbered(MAX_CHANNEL_PAGES, (page) => ({
    id: `page.channel.${page}`,
    group: 'Channel pages',
    label: `Channel page ${page}`,
    run: ({ store }) => {
      const offset = (page - 1) * store.channelsPerPage();
      if (offset < UNIVERSE_SIZE) store.showChannelPage(universeStart(store.shownUniverse()) + offset);
    },
  })),
  // The next and the one before, within the universe shown: for the arrows of a MIDI controller too.
  ...[-1, 1].map(
    (step): DeskAction => ({
      id: `page.channel.${step > 0 ? 'next' : 'previous'}`,
      group: 'Channel pages',
      label: step > 0 ? 'Next channel page' : 'Previous channel page',
      run: ({ store }) => {
        const start = universeStart(store.shownUniverse());
        const first = store.firstChannel() + step * store.channelsPerPage();
        if (first >= start && first < start + UNIVERSE_SIZE) store.showChannelPage(first);
      },
    }),
  ),
  ...numbered(MAX_MEMORY_PAGES, (page) => ({
    id: `page.memory.${page}`,
    group: 'Memory pages',
    label: `Memory page ${page}`,
    run: ({ store }) => {
      const first = (page - 1) * store.memoriesPerPage() + 1;
      if (first <= store.shownMemories()) store.showMemoryPage(first);
    },
  })),
  ...[-1, 1].map(
    (step): DeskAction => ({
      id: `page.memory.${step > 0 ? 'next' : 'previous'}`,
      group: 'Memory pages',
      label: step > 0 ? 'Next memory page' : 'Previous memory page',
      run: ({ store }) => {
        const first = store.firstMemory() + step * store.memoriesPerPage();
        if (first >= 1 && first <= store.shownMemories()) store.showMemoryPage(first);
      },
    }),
  ),
  ...numbered(MAX_EFFECT_PAGES, (page) => ({
    id: `page.effect.${page}`,
    group: 'Effect pages',
    label: `Effect page ${page}`,
    run: ({ store }) => {
      const first = (page - 1) * store.effectsPerPage() + 1;
      if (first <= store.shownEffects()) store.showEffectPage(first);
    },
  })),
  ...[-1, 1].map(
    (step): DeskAction => ({
      id: `page.effect.${step > 0 ? 'next' : 'previous'}`,
      group: 'Effect pages',
      label: step > 0 ? 'Next effect page' : 'Previous effect page',
      run: ({ store }) => {
        const first = store.firstEffect() + step * store.effectsPerPage();
        if (first >= 1 && first <= store.shownEffects()) store.showEffectPage(first);
      },
    }),
  ),
  ...numbered(MAX_SOUND_PAGES, (page) => ({
    id: `page.sound.${page}`,
    group: 'Sound pages',
    label: `Sound page ${page}`,
    run: ({ store }) => {
      const first = (page - 1) * store.soundsPerPage() + 1;
      if (first <= store.shownSounds()) store.showSoundPage(first);
    },
  })),
  ...[-1, 1].map(
    (step): DeskAction => ({
      id: `page.sound.${step > 0 ? 'next' : 'previous'}`,
      group: 'Sound pages',
      label: step > 0 ? 'Next sound page' : 'Previous sound page',
      run: ({ store }) => {
        const first = store.firstSound() + step * store.soundsPerPage();
        if (first >= 1 && first <= store.shownSounds()) store.showSoundPage(first);
      },
    }),
  ),

  // All 8192; the Keyboard panel lists those of the project's universes, and a key of a universe
  // the project does not have does nothing.
  ...numbered(MAX_CHANNELS, (channel) => ({
    id: `channel.${channel}`,
    group: 'Channel keys',
    label: `Channel key ${channel}`,
    run: ({ store }) => {
      if (channel <= store.channelCount()) store.pressChannel(channel);
    },
    hold: ({ store }, down) => {
      if (channel <= store.channelCount()) store.holdKey('channel', channel, down);
    },
  })),
  ...numbered(MEMORY_COUNT, (memory) => ({
    id: `memory.${memory}`,
    group: 'Memory keys',
    label: `Memory key ${memory}`,
    run: ({ store }) => store.pressMemory(memory),
    hold: ({ store }, down) => store.holdKey('memory', memory, down),
  })),
  ...numbered(MAX_EFFECTS, (effect) => ({
    id: `effect.${effect}`,
    group: 'Effect keys',
    label: `Effect key ${effect} (start and stop)`,
    run: ({ store }) => store.pressItem('effect', effect),
  })),
  ...numbered(MAX_SOUNDS, (sound) => ({
    id: `sound.${sound}`,
    group: 'Sound keys',
    label: `Sound key ${sound} (start and stop)`,
    run: ({ store }) => store.pressItem('sound', sound),
  })),
];

const BY_ID = new Map(DESK_ACTIONS.map((action) => [action.id, action]));

/** The action with this name, or undefined. A key of the console ("console.12") is one while the console has it. */
export function actionWithId(id: string): DeskAction | undefined {
  return BY_ID.get(id) ?? consoleAction(id);
}

/**
 * The keys of the console of the project: its buttons ("console.12") and the keys of its matrices
 * ("console.12.2.3", row and color from 1), as the Keyboard panel and the MIDI panel list them.
 */
export function consoleActions(plan: ConsolePlan, stage: Pick<StagePlan, 'groups' | 'lights'>): DeskAction[] {
  const actions: DeskAction[] = [];
  plan.pages.forEach((page, index) => {
    const where = page.name || `page ${index + 1}`;
    for (const control of page.controls) {
      if (control.kind === 'button') {
        const action = consoleAction(consoleKey(control.id));
        if (action) actions.push({ ...action, label: `${control.label || `Button ${control.id}`} (console, ${where})` });
      }
      if (control.kind !== 'matrix') continue;
      control.targets.forEach((row, r) => {
        const lights =
          row.kind === 'group'
            ? stage.groups.find((group) => group.id === row.number)?.name
            : stage.lights.find((light) => light.id === row.number)?.name;
        control.colors.forEach((swatch, c) => {
          const action = consoleAction(consoleKey(control.id, r + 1, c + 1));
          const color = swatch.name || swatch.color;
          if (action) actions.push({ ...action, label: `${lights || `Row ${r + 1}`} in ${color} (console, ${where})` });
        });
      });
    }
  });
  return actions;
}

// A key of the console by its name: a button presses (and holds, when it flashes), a key of a matrix colors its row.
function consoleAction(id: string): DeskAction | undefined {
  const key = parseConsoleKey(id);
  if (!key) return undefined;
  const control = (store: DeskStore) => findControl(store.consolePlan(), key.id)?.control;
  if (key.row !== null && key.column !== null) {
    const row = key.row - 1;
    const column = key.column - 1;
    return {
      id,
      group: 'Console keys',
      label: `Console key ${key.id}, row ${key.row}, color ${key.column}`,
      run: ({ store }) => {
        const matrix = control(store);
        if (matrix?.kind === 'matrix') store.pressConsoleCell(matrix, row, column);
      },
    };
  }
  return {
    id,
    group: 'Console keys',
    label: `Console key ${key.id}`,
    run: ({ store }) => {
      const button = control(store);
      if (button?.kind !== 'button') return;
      store.pressConsole(button, true);
      store.pressConsole(button, false);
    },
    hold: ({ store }, down) => {
      const button = control(store);
      if (button?.kind === 'button') store.pressConsole(button, down);
    },
    momentary: (store) => {
      const button = control(store);
      const kind = button?.targets[0]?.kind;
      return button?.kind === 'button' && button.mode !== 'toggle' && kind !== 'key' && kind !== 'page';
    },
  };
}

/**
 * The key a key of the pages shown names: "slot.channel.3" is the channel key under the third
 * channel fader of the page shown ("channel.35" on the second page of 32), "slot.memory.2" and
 * "slot.effect.1" likewise. The keys of a MIDI controller under its faders press them, so they
 * follow the page keys as those faders do. Null for a place beyond the page shown; undefined for a
 * name that is no key of the pages shown.
 */
export function slotKey(id: string, store: DeskStore): string | null | undefined {
  const slot = /^slot\.(channel|memory|effect)\.(\d+)$/.exec(id);
  if (!slot) return undefined;
  const place = Number(slot[2]);
  if (slot[1] === 'channel') {
    const channel = store.firstChannel() + place - 1;
    return place <= store.channelsPerPage() && channel <= store.channelCount() ? `channel.${channel}` : null;
  }
  if (slot[1] === 'memory') {
    const memory = store.firstMemory() + place - 1;
    return place <= store.memoriesPerPage() && memory <= store.shownMemories() ? `memory.${memory}` : null;
  }
  const effect = store.firstEffect() + place - 1;
  return place <= store.effectsPerPage() && effect <= store.shownEffects() ? `effect.${effect}` : null;
}

function view(name: string, label: string, url: string): DeskAction {
  return { id: `view.${name}`, group: 'Views', label, run: ({ navigate }) => navigate(url) };
}

// Prev, Play, Pause and Next do something only while the stack is live, as their keys.
function liveOnly(id: string, label: string, act: (store: DeskStore) => void): DeskAction {
  return {
    id,
    group: 'Stack',
    label,
    run: ({ store }) => {
      if (store.live()) act(store);
    },
  };
}

function numbered(count: number, make: (number: number) => DeskAction): DeskAction[] {
  return Array.from({ length: count }, (_, index) => make(index + 1));
}

// ---------------------------------------------------------------- the keys of the keyboard

/** What a shortcut is made of: the physical key (KeyboardEvent.code) and the keys held with it. */
export interface KeyPress {
  readonly code: string;
  readonly ctrlKey: boolean;
  readonly altKey: boolean;
  readonly shiftKey: boolean;
  readonly metaKey: boolean;
  /**
   * True while AltGr is held (the right Alt of a keyboard like the Czech or Slovak one): Windows
   * then says that Ctrl is held too, by a Ctrl that is not there.
   */
  readonly altGraph?: boolean;
}

/** A key press as the shortcuts read it, from the browser's event. */
export function pressOf(event: KeyboardEvent): KeyPress {
  return {
    code: event.code,
    ctrlKey: event.ctrlKey,
    altKey: event.altKey,
    shiftKey: event.shiftKey,
    metaKey: event.metaKey,
    altGraph: event.getModifierState?.('AltGraph') ?? false,
  };
}

/** The Ctrl and Alt keys, by their codes: a shortcut can name the left or the right one. */
export const SIDED_KEYS = new Set(['ControlLeft', 'ControlRight', 'AltLeft', 'AltRight']);

/** Keys that are never a shortcut by themselves: those that are held with another one. */
const MODIFIERS = new Set([
  'ControlLeft',
  'ControlRight',
  'AltLeft',
  'AltRight',
  'ShiftLeft',
  'ShiftRight',
  'MetaLeft',
  'MetaRight',
  'OSLeft',
  'OSRight',
]);

/**
 * Keys that cannot be a shortcut: Esc stops recording one, and Tab goes from one key of the page
 * to the next.
 */
export const RESERVED_KEYS = new Set(['Escape', 'Tab']);

/**
 * The shortcut a key press makes, like "LeftCtrl+Shift+KeyP": the keys held with it, then the
 * physical key, whatever letter the keyboard's language puts on it. Null for a key that is
 * only held with others, and for one that cannot be a shortcut (see RESERVED_KEYS).
 *
 * `held` are the Ctrl and Alt keys held down, by their codes ("ControlLeft"), as their own presses
 * said them: the browser says only that a Ctrl is held, not which. A Ctrl or Alt whose side is not
 * known (or both of them) is named without one, "Ctrl", and such a shortcut is pressed by either.
 * AltGr is the right Alt, without the Ctrl that Windows adds to it (a left one; a right Ctrl held
 * with AltGr is named).
 */
export function shortcutOf(press: KeyPress, held: ReadonlySet<string> = new Set()): string | null {
  if (!press.code || MODIFIERS.has(press.code) || RESERVED_KEYS.has(press.code)) return null;

  const parts: string[] = [];
  if (press.altGraph) {
    if (held.has('ControlRight')) parts.push('RightCtrl');
    parts.push('RightAlt');
  } else {
    if (press.ctrlKey) parts.push(sideOf(held, 'Control', 'Ctrl'));
    if (press.altKey) parts.push(sideOf(held, 'Alt', 'Alt'));
  }
  if (press.shiftKey) parts.push('Shift');
  if (press.metaKey) parts.push('Meta');
  parts.push(press.code);
  return parts.join('+');
}

// "LeftCtrl" or "RightCtrl" when the key of one side is held; "Ctrl" for both, or for a side not seen.
function sideOf(held: ReadonlySet<string>, code: string, name: string): string {
  const left = held.has(`${code}Left`);
  const right = held.has(`${code}Right`);
  return left === right ? name : `${left ? 'Left' : 'Right'}${name}`;
}

/** A shortcut without the sides of its Ctrl and Alt: "LeftCtrl+KeyZ" as "Ctrl+KeyZ". One kept so is pressed by either key. */
export function withoutSides(shortcut: string): string {
  return shortcut.replace(/\b(?:Left|Right)(Ctrl|Alt)\b/g, '$1');
}

/**
 * The shortcuts a key press presses, in order: the first one that a key of the desk has wins.
 * First the press with the sides of its Ctrl and Alt ("RightCtrl+KeyZ"), then without them
 * ("Ctrl+KeyZ"). An AltGr press on Windows, which the desk named "Ctrl+Alt+..." before it told the
 * sides apart, comes last in that old name too, so that a shortcut recorded with AltGr then still
 * answers to it. Empty for a key that is never a shortcut.
 */
export function shortcutsOf(press: KeyPress, held: ReadonlySet<string> = new Set()): string[] {
  const shortcut = shortcutOf(press, held);
  if (shortcut === null) return [];

  const before = press.altGraph && press.ctrlKey && press.altKey ? shortcutOf({ ...press, altGraph: false }) : null;
  return [...new Set([shortcut, withoutSides(shortcut), before ?? shortcut])];
}

const KEY_NAMES: Readonly<Record<string, string>> = {
  LeftCtrl: 'Left Ctrl',
  RightCtrl: 'Right Ctrl',
  LeftAlt: 'Left Alt',
  RightAlt: 'Right Alt',
  Space: 'Space',
  Enter: 'Enter',
  Backspace: 'Backspace',
  Delete: 'Delete',
  Insert: 'Insert',
  Home: 'Home',
  End: 'End',
  PageUp: 'Page Up',
  PageDown: 'Page Down',
  ArrowUp: 'Up',
  ArrowDown: 'Down',
  ArrowLeft: 'Left',
  ArrowRight: 'Right',
  Minus: '-',
  Equal: '=',
  BracketLeft: '[',
  BracketRight: ']',
  Backslash: '\\',
  Semicolon: ';',
  Quote: "'",
  Backquote: '`',
  Comma: ',',
  Period: '.',
  Slash: '/',
  IntlBackslash: '\\ (left)',
  NumpadAdd: 'Num +',
  NumpadSubtract: 'Num -',
  NumpadMultiply: 'Num *',
  NumpadDivide: 'Num /',
  NumpadDecimal: 'Num .',
  NumpadEnter: 'Num Enter',
};

/** A shortcut as people write it: "Ctrl + Shift + P", "Num 5", "Space". */
export function shortcutName(shortcut: string): string {
  return shortcut
    .split('+')
    .map((part) => {
      if (/^Key[A-Z]$/.test(part)) return part.slice(3);
      if (/^Digit\d$/.test(part)) return part.slice(5);
      if (/^Numpad\d$/.test(part)) return `Num ${part.slice(6)}`;
      return KEY_NAMES[part] ?? part;
    })
    .join(' + ');
}
