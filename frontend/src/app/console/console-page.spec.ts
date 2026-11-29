import { ComponentFixture, TestBed } from '@angular/core/testing';
import { App } from '../app';
import { DeskSettings } from '../desk/desk-settings';
import { DeskStore } from '../desk/desk-store';
import { EMPTY_STAGE, StagePlan } from '../desk/desk-types';
import { Keyboard } from '../desk/keyboard';
import { DeskMidi } from '../midi/desk-midi';
import { deskPageHelpers, FakeConnection, MIDI, startDeskPage } from '../testing/desk-page.testing';
import type { SoundInputView } from '../sounds/sound-to-light';
import { CLOCK_HOLD_MS } from './console-clock/console-clock';
import { ConsoleControl, ConsolePlan, newControl, target } from './console';

describe('the desk page: the Console view', () => {
  let connection: FakeConnection;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;
  let store: DeskStore;
  const { show, button, buttonIn, press, until, textOf } = deskPageHelpers(() => ({
    connection,
    fixture,
    page,
    store,
  }));

  beforeEach(async () => {
    ({ connection, fixture, page, store } = await startDeskPage());
  });

  const control = (
    kind: ConsoleControl['kind'],
    id: number,
    x: number,
    y: number,
    width: number,
    height: number,
    change: Partial<ConsoleControl> = {},
  ) => ({
    ...newControl(kind, id, { x, y, width, height }, { groups: [] }),
    ...change,
  });

  /** The desk program sends a console, as after another page laid it out. */
  async function consoleWith(...controls: ConsoleControl[]): Promise<void> {
    connection.emit('ConsoleChanged', {
      pages: [{ name: 'Opener', controls }],
      groups: [],
    } satisfies ConsolePlan);
    await fixture.whenStable();
  }

  /** The key of a button of the console, by its number. */
  function key(id: number): HTMLButtonElement {
    const found = page.querySelector<HTMLButtonElement>(`button[data-action="console.${id}"]`);
    if (!found) throw new Error(`no key console.${id}`);
    return found;
  }

  /** A finger on a key and off it again. (jsdom knows no PointerEvent; a MouseEvent of that name does the same here.) */
  async function hold(element: HTMLElement, down: boolean): Promise<void> {
    element.dispatchEvent(
      new MouseEvent(down ? 'pointerdown' : 'pointerup', { bubbles: true, button: 0 }),
    );
    await fixture.whenStable();
  }

  it('says how to begin, and Edit with + Page and a kind under Add lays out the first page', async () => {
    await show('/console');
    expect(textOf('lm-console-view .empty')).toContain('no console yet');

    await press(button('Edit the console'));
    await press(button('+ Page'));
    expect(connection.last('SetConsole')).toEqual([{ pages: [{ name: '', controls: [] }], groups: [] }]);
    expect(button('Page 1').getAttribute('aria-pressed')).toBe('true');

    await press(button('Button'));
    const [plan] = connection.last('SetConsole') as [ConsolePlan];
    const added = plan.pages[0].controls[0];
    expect([added.kind, added.x, added.y, added.width, added.height]).toEqual([
      'button',
      1,
      1,
      1,
      1,
    ]);
    expect(added.targets).toEqual([target('memory', 1)]);
    // its settings show at the right, until ✕ closes them
    expect(textOf('lm-control-panel h3')).toBe('Button');
    await press(button('Close the settings'));
    expect(page.querySelector('lm-control-panel')).toBeNull();
    expect(page.querySelector('lm-page-panel')).not.toBeNull();
  });

  it('a button switches its memory, one of a group switches the others off, and a key of the group starts its clock', async () => {
    await consoleWith(
      control('button', 1, 1, 1, 1, 1, {
        label: 'Intro',
        group: 'Looks',
        targets: [target('memory', 1)],
      }),
      control('button', 2, 2, 1, 1, 1, {
        label: 'Chorus',
        group: 'Looks',
        targets: [target('memory', 2)],
      }),
      control('clock', 3, 3, 1, 3, 1, { show: 'since', group: 'Looks' }),
    );
    await show('/console');
    expect(textOf('lm-console-clock .digits')).toBe('--:--:--');

    await hold(key(1), true);
    await hold(key(1), false);
    expect(store.memoryLevels().slice(0, 2)).toEqual([255, 0]);
    expect(key(1).classList).toContain('level-3');
    expect(key(1).getAttribute('aria-pressed')).toBe('true');
    expect(connection.last('StartConsoleClocks')).toEqual(['Looks']);
    expect(textOf('lm-console-clock .digits')).toBe('00:00:00');

    await hold(key(2), true);
    await hold(key(2), false);
    expect(store.memoryLevels().slice(0, 2)).toEqual([0, 255]);

    // a press on the lit one switches it off; Main's memory key is the same thing
    await hold(key(2), true);
    expect(store.memoryLevels()[1]).toBe(0);
  });

  it('a flash holds while it is held, by a finger, a key of a MIDI controller or a shortcut alike', async () => {
    await consoleWith(
      control('button', 1, 1, 1, 2, 2, {
        label: 'Blinders',
        mode: 'flash',
        targets: [target('channel', 7)],
      }),
    );
    await show('/console');

    await hold(key(1), true);
    expect(store.channels()[6]).toBe(255);
    await hold(key(1), false);
    expect(store.channels()[6]).toBe(0);

    const keyboard = TestBed.inject(Keyboard);
    keyboard.midiKey('console.1', true);
    expect(store.channels()[6]).toBe(255);
    keyboard.midiKey('console.1', false);
    expect(store.channels()[6]).toBe(0);
  });

  it('a matrix gives the lights of a row the color of its key, and that key lights', async () => {
    const stage: StagePlan = {
      ...EMPTY_STAGE,
      lights: [
        {
          id: 1,
          name: 'Wash',
          address: 1,
          channels: 'RGB',
          color: null,
          x: 2,
          y: 2,
          angle: 0,
          shape: 'round',
          width: 1,
          depth: 1,
        },
      ],
      groups: [{ id: 5, name: 'Front', lights: [1], note: '' }],
    };
    connection.emit('StageChanged', stage);
    await consoleWith(
      control('matrix', 1, 1, 1, 3, 1, {
        targets: [target('group', 5)],
        colors: [
          { name: 'Red', color: '#ff0000' },
          { name: 'Blue', color: '#0000ff' },
        ],
      }),
    );
    await show('/console');
    expect(textOf('lm-console-matrix .name')).toBe('Front');

    await press(button('Front in Blue'));
    expect(store.channels().slice(0, 3)).toEqual([0, 0, 255]);
    await until(() => button('Front in Blue').classList.contains('level-3'));
    expect(button('Front in Red').classList).toContain('level-1');
  });

  it('a slider moves its memory as the memory fader does, and a clock shows the time the desk program says', async () => {
    connection.consoleClocks = [{ id: 2, seconds: 161, paused: false }];
    await consoleWith(
      control('slider', 1, 1, 1, 1, 4, { targets: [target('memory', 5)] }),
      control('clock', 2, 2, 1, 4, 2, { show: 'since', group: 'Looks', size: 'large' }),
    );
    connection.emit('ConsoleClocksChanged', connection.consoleClocks);
    await show('/console');

    const fader = page.querySelector<HTMLElement>('lm-console-slider lm-fader')!;
    expect(fader.getAttribute('data-fader')).toBe('fader.console.1.1'); // the console's own, for MIDI, OSC and Listen
    fader.dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }));
    await fixture.whenStable();
    expect(store.memoryLevels()[4]).toBe(255);
    expect(textOf('lm-console-slider .value')).toBe('255');
    expect(textOf('lm-console-clock .digits')).toBe('00:02:41');
  });

  it('Sound to light shows what its input hears, lights on each beat, and a press switches its input off', async () => {
    await consoleWith(control('music', 1, 1, 1, 4, 2));
    await show('/console');
    expect(textOf('lm-console-music .none')).toContain('Waiting for the desk program');
    expect(textOf('lm-console-music .title')).toContain('Sound to light');
    expect(textOf('lm-console-music .input')).toBe("The PC's default input");

    const heard: SoundInputView = {
      input: '',
      name: 'Microphone (Realtek(R) Audio)',
      on: true,
      state: 'listening',
      problem: null,
      level: 0.5,
      bass: 0.9,
      mid: 0.4,
      treble: 0.2,
      bands: [],
      beats: 3,
      bpm: 128,
    };
    connection.emit('SoundToLightChanged', { inputs: [heard] });
    await fixture.whenStable();
    expect(textOf('lm-console-music .bpm')).toBe('128 BPM');
    expect(textOf('lm-console-music .input')).toBe('Microphone (Realtek(R) Audio)');
    const bars = [...page.querySelectorAll<HTMLElement>('lm-console-music .bar')];
    expect(bars.map((bar) => bar.style.getPropertyValue('--value'))).toEqual(['0.9', '0.4', '0.2']);
    expect(page.querySelector('lm-console-music .lamp.lit')).toBeNull();

    // the next beat lights the lamp a moment
    connection.emit('SoundToLightChanged', { inputs: [{ ...heard, beats: 4 }] });
    await fixture.whenStable();
    expect(page.querySelector('lm-console-music .lamp.lit')).not.toBeNull();

    // pressed, it switches its input off
    const music = page.querySelector<HTMLElement>('lm-console-music')!;
    expect(music.getAttribute('aria-pressed')).toBe('true');
    music.click();
    await fixture.whenStable();
    expect(connection.last('SetSoundInput')).toEqual(['', false]);
    expect(music.getAttribute('aria-pressed')).toBe('false');
    expect(textOf('lm-console-music .state')).toBe('Off');

    // an input that is not there says why
    connection.emit('SoundToLightChanged', {
      inputs: [
        { ...heard, name: '', state: 'missing', problem: 'This PC has no sound input now.' },
      ],
    });
    await fixture.whenStable();
    expect(textOf('lm-console-music .none')).toBe('This PC has no sound input now.');
  });

  it('the settings of a Sound to light name its input or output among those of the PC, and whether its tempo counts', async () => {
    await consoleWith(control('music', 1, 1, 1, 4, 2));
    await show('/console');
    await press(button('Edit the console'));
    await choose(0);

    const input = page.querySelector<HTMLSelectElement>('lm-control-panel #control-1-input')!;
    await until(() => input.options.length === 6);
    expect([...input.querySelectorAll('optgroup')].map((group) => group.label)).toEqual([
      'Inputs',
      'Outputs (what the PC plays on them)',
    ]);
    expect([...input.options].map((option) => option.textContent?.trim())).toEqual([
      "The PC's default (Microphone (Realtek(R) Audio))",
      'Line In (USB Audio)',
      'Microphone (Realtek(R) Audio)',
      "The PC's default (Speakers (Realtek(R) Audio))",
      'Speakers (Realtek(R) Audio)',
      'USB Audio CODEC',
    ]);
    input.value = 'Line In (USB Audio)';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].input).toBe('Line In (USB Audio)');

    // an output: what the PC plays on it
    input.value = 'output:USB Audio CODEC';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].input).toBe('output:USB Audio CODEC');
    expect(input.selectedOptions[0].textContent?.trim()).toBe('USB Audio CODEC');

    // one that is not on this PC is kept, and says so
    connection.soundInputs = connection.soundInputs.filter(
      (choice) => !choice.name.startsWith('USB'),
    );
    await press(button('Edit the console'));
    await press(button('Edit the console'));
    await choose(0);
    const again = page.querySelector<HTMLSelectElement>('lm-control-panel #control-1-input')!;
    await until(() => again.options.length === 6);
    expect(again.selectedOptions[0].textContent?.trim()).toBe(
      'Output: USB Audio CODEC (not on this PC)',
    );

    const tempo = [...page.querySelectorAll<HTMLLabelElement>('lm-control-panel label.tick')].find(
      (label) => label.textContent?.includes('Its tempo sets the rate'),
    )!;
    expect(tempo.querySelector('input')!.checked).toBe(true);
    tempo.querySelector('input')!.click();
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].tempo).toBe(false);
  });

  it('a Sound to light shows 16 bars of the sound from low to high, as its settings choose', async () => {
    await consoleWith(control('music', 1, 1, 1, 6, 3, { bars: 16 }));
    await show('/console');
    const bands = Array.from({ length: 32 }, (_, band) => (band < 4 ? 0.8 : band / 64));
    connection.emit('SoundToLightChanged', {
      inputs: [
        {
          input: '',
          name: 'Microphone (Realtek(R) Audio)',
          on: true,
          state: 'listening',
          problem: null,
          level: 0.5,
          bass: 0.9,
          mid: 0.4,
          treble: 0.2,
          bands,
          beats: 0,
          bpm: null,
        },
      ],
    });
    await fixture.whenStable();
    const bars = [...page.querySelectorAll<HTMLElement>('lm-console-music .bar')];
    expect(bars.length).toBe(16);
    expect(bars.map((bar) => Number(bar.style.getPropertyValue('--value'))).slice(0, 3)).toEqual([
      0.8,
      0.8,
      5 / 64,
    ]); // each the louder of its two bands
    expect(page.querySelector('lm-console-music .bar .name')).toBeNull();

    // the settings: 3, 8, 16 or 32
    await press(button('Edit the console'));
    await choose(0);
    const choices = [
      ...page.querySelectorAll<HTMLButtonElement>('lm-control-panel [role="group"] button'),
    ];
    expect(choices.map((choice) => choice.textContent?.trim())).toEqual(['3', '8', '16', '32']);
    expect(choices[2].getAttribute('aria-pressed')).toBe('true');
    await press(choices[3]);
    expect(store.consolePlan().pages[0].controls[0].bars).toBe(32);
  });

  it('a Sound to light of an output says so, and a press switches that output off', async () => {
    await consoleWith(control('music', 1, 1, 1, 4, 2, { input: 'output:' }));
    await show('/console');
    expect(textOf('lm-console-music .input')).toBe("The PC's default output");

    connection.emit('SoundToLightChanged', {
      inputs: [
        {
          input: 'output:',
          name: 'Speakers (Realtek(R) Audio)',
          on: true,
          state: 'listening',
          problem: null,
          level: 0,
          bass: 0,
          mid: 0,
          treble: 0,
          bands: [],
          beats: 0,
          bpm: null,
        },
      ],
    });
    await fixture.whenStable();
    expect(textOf('lm-console-music .input')).toBe('Output: Speakers (Realtek(R) Audio)');

    page.querySelector<HTMLElement>('lm-console-music')!.click();
    await fixture.whenStable();
    expect(connection.last('SetSoundInput')).toEqual(['output:', false]);
  });

  it('a button of the beat lights on a press, flashes its memory on the beats the desk program sends, and goes out on the next press', async () => {
    await consoleWith(
      control('music', 1, 1, 1, 4, 2),
      control('button', 2, 5, 1, 1, 1, {
        label: 'Strobe',
        mode: 'beat',
        every: 2,
        targets: [target('memory', 12)],
      }),
    );
    await show('/console');
    expect(key(2).classList).toContain('level-1');

    await press(key(2));
    expect(connection.last('SetConsoleBeat')).toEqual([2, true]);
    expect(key(2).classList).toContain('level-3');

    // a beat: memory 12 at full for the moment of the flash, then as it was
    connection.emit('ConsoleBeat', 2, true);
    await fixture.whenStable();
    expect(store.memoryLevels()[11]).toBe(255);
    connection.emit('ConsoleBeat', 2, false);
    await fixture.whenStable();
    expect(store.memoryLevels()[11]).toBe(0);

    await press(key(2));
    expect(connection.last('SetConsoleBeat')).toEqual([2, false]);
    expect(key(2).classList).toContain('level-1');

    // lit on another page: every page shows it lit
    connection.emit('ConsoleBeatsChanged', [2]);
    await fixture.whenStable();
    expect(key(2).classList).toContain('level-3');
  });

  it('the settings of a button make it one of the beat: how often it flashes, and the Sound to light it follows', async () => {
    await consoleWith(
      control('music', 1, 1, 1, 4, 2, { label: 'Band' }),
      control('music', 2, 5, 1, 4, 2, { label: 'DJ', input: 'Line In (USB Audio)' }),
      control('button', 3, 10, 1, 1, 1, { targets: [target('memory', 12)] }),
    );
    await show('/console');
    await press(button('Edit the console'));
    await choose(2);
    await press(button('Beat'));
    expect(store.consolePlan().pages[0].controls[2].mode).toBe('beat');

    const every = page.querySelector<HTMLSelectElement>('lm-control-panel #control-3-every')!;
    every.value = '4';
    every.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[2].every).toBe(4);

    const music = page.querySelector<HTMLSelectElement>('lm-control-panel #control-3-music')!;
    expect([...music.options].map((option) => option.textContent?.trim())).toEqual([
      'The first Sound to light',
      'Band (Opener)',
      'DJ (Opener)',
    ]);
    music.value = '2';
    music.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[2].music).toBe(2);
  });

  it('a clock shows hours, minutes and seconds at first, and its settings leave some out, never all', async () => {
    connection.consoleClocks = [{ id: 1, seconds: 3725, paused: false }];
    await consoleWith(control('clock', 1, 1, 1, 4, 2, { show: 'since' }));
    connection.emit('ConsoleClocksChanged', connection.consoleClocks);
    await show('/console');
    expect(textOf('lm-console-clock .digits')).toBe('01:02:05');

    await press(button('Edit the console'));
    await choose(0);
    await press(button('Hours'));
    expect(store.consolePlan().pages[0].controls[0].units).toBe('ms');
    expect(textOf('lm-console-clock .digits')).toBe('62:05');
    await press(button('Minutes'));
    await press(button('Seconds')); // the last one stays
    expect(store.consolePlan().pages[0].controls[0].units).toBe('s');
  });

  it('a click on a clock pauses it and lets it go on, and holding it a second puts it back at its start', async () => {
    await consoleWith(
      control('clock', 1, 1, 1, 4, 2, { label: 'Doors open', show: 'countdown', seconds: 1200 }),
    );
    await show('/console');
    const clock = page.querySelector<HTMLElement>('lm-console-clock')!;
    const presses = () =>
      connection.methods().filter((method) => method === 'PressConsoleClock').length;
    expect(textOf('lm-console-clock .digits')).toBe('00:20:00');

    // pressed and let go: it starts at 20:00, not a second more
    await hold(clock, true);
    await hold(clock, false);
    expect(connection.last('PressConsoleClock')).toEqual([1]);
    expect(clock.classList).toContain('running');
    expect(textOf('lm-console-clock .digits')).toBe('00:20:00');

    // the next click pauses it
    await hold(clock, true);
    await hold(clock, false);
    expect(presses()).toBe(2);
    expect(clock.classList).toContain('paused');
    expect(textOf('lm-console-clock .what')).toContain('paused');

    // held for a second: back at its start, where it stays; the release after it presses nothing
    await hold(clock, true);
    expect(page.querySelector('lm-console-clock .ring')).not.toBeNull();
    await new Promise((resolve) => setTimeout(resolve, CLOCK_HOLD_MS + 50));
    await fixture.whenStable();
    expect(connection.last('ResetConsoleClock')).toEqual([1]);
    await hold(clock, false);
    expect(presses()).toBe(2);
    expect(page.querySelector('lm-console-clock .ring')).toBeNull();
    expect(clock.classList).not.toContain('running');
    expect(clock.classList).not.toContain('paused');
    expect(textOf('lm-console-clock .digits')).toBe('00:20:00');
  });

  it('a clock whose click is switched off takes no click, one whose hold is off no hold, and its settings say so', async () => {
    connection.consoleClocks = [{ id: 2, seconds: 30, paused: false }];
    await consoleWith(
      control('clock', 1, 1, 1, 4, 2, { show: 'since', click: false }),
      control('clock', 2, 6, 1, 4, 2, { show: 'since', hold: false }),
      control('clock', 3, 11, 1, 4, 2, { show: 'countdown', click: false, hold: false }),
    );
    connection.emit('ConsoleClocksChanged', connection.consoleClocks);
    await show('/console');
    const [first, second, third] = [...page.querySelectorAll<HTMLElement>('lm-console-clock')];

    await hold(first, true);
    await hold(first, false);
    expect(connection.last('PressConsoleClock')).toBeUndefined();
    await hold(second, true);
    expect(page.querySelector('lm-console-clock .ring')).toBeNull();
    await hold(second, false);
    expect(connection.last('PressConsoleClock')).toEqual([2]);
    expect(third.getAttribute('role')).toBeNull(); // neither: nothing to press

    await press(button('Edit the console'));
    await choose(0);
    const ticks = [...page.querySelectorAll<HTMLLabelElement>('lm-control-panel label.tick')];
    expect(ticks.map((tick) => tick.textContent?.trim())).toEqual([
      'A click starts it, pauses it and lets it go on',
      'Held for a second, it goes back to its start',
    ]);
    expect(ticks.map((tick) => tick.querySelector('input')!.checked)).toEqual([false, true]);
    ticks[0].querySelector('input')!.click();
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].click).toBe(true);
  });

  it('while laid out, a control moves with the arrow keys, never over another, and its settings change it', async () => {
    await consoleWith(
      control('button', 1, 1, 1, 1, 1, { label: 'Intro' }),
      control('button', 2, 3, 1, 1, 1, { label: 'Chorus' }),
    );
    await show('/console');
    await press(button('Edit the console'));
    expect(page.querySelectorAll('lm-console-view .square').length).toBe(160);
    expect(page.querySelector('button[data-action="console.1"]')).toBeNull(); // nothing to press while laid out

    const place = page.querySelector<HTMLElement>('lm-console-view .place')!;
    place.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    await fixture.whenStable();
    expect((connection.last('SetConsole') as [ConsolePlan])[0].pages[0].controls[0].x).toBe(2);
    place.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].x).toBe(2); // the other one lies at 3

    place.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await fixture.whenStable();
    const label = page.querySelector<HTMLInputElement>('lm-control-panel input[type="text"]')!;
    label.value = 'Verse';
    label.dispatchEvent(new Event('input'));
    await press(button('Flash'));
    const changed = store.consolePlan().pages[0].controls[0];
    expect([changed.label, changed.mode]).toEqual(['Verse', 'flash']);
  });

  /** A stage of one moving head of the library (pan, tilt, a color wheel, a shutter, a dimmer) in a group "Heads". */
  function headStage(): StagePlan {
    return {
      ...EMPTY_STAGE,
      lights: [
        {
          id: 1,
          name: 'Head',
          address: 1,
          channels: 'PTXSD',
          color: null,
          x: 2,
          y: 2,
          angle: 0,
          shape: 'round',
          width: 1,
          depth: 1,
          type: 1,
        },
      ],
      types: [
        {
          id: 1,
          maker: 'Maker',
          model: 'Spot',
          mode: '5-channel',
          source: 'maker/spot',
          channels: [
            { name: 'Pan', code: 'P' },
            { name: 'Tilt', code: 'T' },
            {
              name: 'Color Wheel',
              code: 'X',
              ranges: [
                { from: 0, to: 7, label: 'Open' },
                { from: 8, to: 14, label: 'Red', color: '#ff0000' },
                { from: 36, to: 42, label: 'Blue', color: '#007fff' },
              ],
            },
            {
              name: 'Shutter',
              code: 'S',
              ranges: [
                { from: 0, to: 7, label: 'Closed' },
                { from: 8, to: 15, label: 'Open' },
                { from: 16, to: 131, label: 'Strobe' },
              ],
            },
            { name: 'Dimmer', code: 'D' },
          ],
        },
      ],
      groups: [{ id: 7, name: 'Heads', lights: [1], note: '' }],
    };
  }

  it('a matrix turns the color wheel of moving heads to the slot nearest its color, and a lit key takes its row down', async () => {
    connection.emit('StageChanged', headStage());
    await consoleWith(
      control('matrix', 1, 1, 1, 4, 1, {
        targets: [target('group', 7)],
        colors: [
          { name: 'Red', color: '#ff0000' },
          { name: 'Blue', color: '#0000ff' },
          { name: 'White', color: '#ffffff' },
        ],
      }),
    );
    await show('/console');

    // pan, tilt, the wheel at its blue slot, the shutter open, the dimmer at full
    await press(button('Heads in Blue'));
    expect(store.channels().slice(0, 5)).toEqual([0, 0, 36, 8, 255]);
    await until(() => button('Heads in Blue').classList.contains('level-3'));
    expect(button('Heads in Red').classList).toContain('level-1');

    await press(button('Heads in White')); // the open slot is white
    expect(store.channels()[2]).toBe(0);
    await until(() => button('Heads in White').classList.contains('level-3'));

    // lit, pressed again: the row goes down, and the shutter it opened closes again
    await press(button('Heads in White'));
    expect(store.channels().slice(3, 5)).toEqual([0, 0]);
  });

  it('a button of a light switches it on and off, and off it closes the shutter it opened', async () => {
    connection.emit('StageChanged', headStage());
    await consoleWith(control('button', 1, 1, 1, 1, 1, { targets: [target('fixture', 1)] }));
    await show('/console');

    await hold(key(1), true);
    await hold(key(1), false);
    expect(store.channels().slice(3, 5)).toEqual([8, 255]);
    await hold(key(1), true);
    await hold(key(1), false);
    expect(store.channels().slice(3, 5)).toEqual([0, 0]);
  });

  /** Chooses a control while the console is laid out, as Enter on it does. */
  async function choose(index: number): Promise<void> {
    const place = page.querySelectorAll<HTMLElement>('lm-console-view .place')[index];
    place.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await fixture.whenStable();
  }

  it('a button of a key of the desk says which key, and Del of a page with controls asks first', async () => {
    await consoleWith(control('button', 1, 1, 1, 1, 1, { targets: [target('key', 0, { key: 'stack.play' })] }));
    await show('/console');
    await press(button('Edit the console'));
    await choose(0);

    const which = page.querySelector<HTMLSelectElement>('lm-control-panel select[aria-label="Drives: which one"]')!;
    expect(which.value).toBe('stack.play');
    which.value = 'master.blackout';
    which.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].targets[0].key).toBe('master.blackout');

    await press(button('Close the settings'));
    await press(buttonIn('lm-page-panel', 'Del'));
    expect(textOf('lm-confirm-dialog h2')).toBe('Delete the page Opener?');
    expect(textOf('lm-confirm-dialog .text')).toContain('Its control goes with it.');
    await press(buttonIn('lm-confirm-dialog', 'Cancel'));
    expect(store.consolePlan().pages.length).toBe(1);
    await press(buttonIn('lm-page-panel', 'Del'));
    await press(buttonIn('lm-confirm-dialog', 'Delete'));
    expect(store.consolePlan().pages.length).toBe(0);
  });

  it('the group of a button is one of a list; + makes one by its name, and Groups renames and takes them away', async () => {
    await consoleWith(
      control('button', 1, 1, 1, 1, 1, { label: 'Intro', group: 'Looks' }),
      control('button', 2, 2, 1, 1, 1, { label: 'Fog' }),
    );
    await show('/console');
    await press(button('Edit the console'));
    await choose(1);

    const select = page.querySelector<HTMLSelectElement>('lm-control-panel #control-2-group')!;
    expect([...select.options].map((option) => option.textContent?.trim())).toEqual(['None', 'Looks']);

    await press(button('A new group'));
    const field = page.querySelector<HTMLInputElement>('#new-group-name')!;
    field.value = 'Looks';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(textOf('#new-group-hint')).toBe('There is a group "Looks" already.');
    expect(buttonIn('lm-new-group-dialog', 'Add').disabled).toBe(true);
    field.value = 'Heads';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await press(buttonIn('lm-new-group-dialog', 'Add'));
    expect(store.consolePlan().groups).toEqual(['Looks', 'Heads']);
    expect(store.consolePlan().pages[0].controls[1].group).toBe('Heads');

    // the Groups window: a new name goes into every button of the group, ✕ takes a group away
    await press(button('Groups'));
    const names = page.querySelectorAll<HTMLInputElement>('lm-groups-dialog input');
    expect([...names].map((name) => name.value)).toEqual(['Looks', 'Heads']);
    names[0].value = 'Songs';
    names[0].dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(store.consolePlan().pages[0].controls[0].group).toBe('Songs');
    await press(button('Delete the group Heads'));
    expect(store.consolePlan().groups).toEqual(['Songs']);
    expect(store.consolePlan().pages[0].controls[1].group).toBe('');
  });

  it('learns a MIDI control and records a shortcut for the keys and faders of a control in its settings', async () => {
    connection.midi = { ...MIDI, mappings: [] };
    connection.emit('MidiChanged', connection.midi);
    await consoleWith(
      control('button', 1, 1, 1, 1, 1, { label: 'Blinders' }),
      control('slider', 2, 2, 1, 2, 3, { targets: [target('group', 1), target('master')] }),
    );
    await show('/console');
    await until(() => TestBed.inject(DeskMidi).state() !== null);
    await press(button('Edit the console'));
    await choose(1);

    const what = [...page.querySelectorAll('lm-control-keys .what')].map((item) => item.textContent?.trim());
    expect(what).toEqual(['Fader 1: Group', 'Fader 2: Master']);
    await press(button('Learn a MIDI control for Fader 2: Master'));
    expect(connection.last('LearnMidi')).toEqual(['fader.console.2.2']);
    expect(textOf('lm-control-keys .said')).toContain('Press or move a control');

    // the desk program learned it: the control shows, and ✕ takes it away
    connection.emit('MidiChanged', {
      ...connection.midi,
      learning: null,
      mappings: [{ ...MIDI.mappings[1], target: 'fader.console.2.2' }],
    });
    await fixture.whenStable();
    expect(textOf('lm-control-keys [data-reached="fader.console.2.2"] .one')).toContain('APC mini mk2: CC 48, channel 1');
    await press(buttonIn('lm-control-keys', 'Take APC mini mk2: CC 48, channel 1 away from Fader 2: Master'));
    expect(connection.last('SetMidiMappings')).toEqual([[]]);

    // a button has a shortcut too
    await choose(0);
    await press(button('Set the shortcut of The button'));
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'b', code: 'KeyB', bubbles: true }));
    await fixture.whenStable();
    expect(TestBed.inject(DeskSettings).shortcuts()['console.1']).toBe('KeyB');
    expect(textOf('lm-control-keys .one')?.replace(/\s+/g, ' ')).toBe('B ✕');
  });

  it('moves a fader of a group by MIDI, and says where it stands for the motors', async () => {
    connection.emit('StageChanged', {
      ...EMPTY_STAGE,
      lights: [
        { id: 1, name: 'Wash', address: 1, channels: 'D', color: null, x: 2, y: 2, angle: 0, shape: 'round', width: 1, depth: 1 },
      ],
      groups: [{ id: 5, name: 'Front', lights: [1], note: '' }],
    } satisfies StagePlan);
    await consoleWith(control('slider', 1, 1, 1, 1, 3, { targets: [target('group', 5)] }));
    await show('/console');
    connection.emit('MidiRole', { controls: true, keys: [] });
    await fixture.whenStable();

    connection.emit('MidiFader', 'fader.console.1.1', 200);
    await fixture.whenStable();
    expect(store.channels()[0]).toBe(200);
    await until(() => connection.last('ReportMidiFaders') !== undefined);
    expect(connection.last('ReportMidiFaders')).toEqual([[{ fader: 'fader.console.1.1', position: 200 }]]);
  });
});
