import { ComponentFixture, TestBed } from '@angular/core/testing';
import { App } from '../app';
import { ACTION_GROUPS, actionWithId } from '../desk/desk-actions';
import { DeskSettings } from '../desk/desk-settings';
import { DeskStore } from '../desk/desk-store';
import { Effect } from './effects';
import { deskPageHelpers, FakeConnection, startDeskPage } from '../testing/desk-page.testing';

describe('the desk page: effects', () => {
  let connection: FakeConnection;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;
  let store: DeskStore;
  const { show, button, press, until, lenses, stageLight, planWith, wait } = deskPageHelpers(
    () => ({ connection, fixture, page, store }),
  );

  beforeEach(async () => {
    ({ connection, fixture, page, store } = await startDeskPage());
  });

  /** An effect of the project, as the desk program keeps it. */
  function anEffect(number: number, more: Partial<Effect> = {}): Effect {
    return {
      number,
      name: `Effect ${number}`,
      kind: 'intensity',
      shape: 'sine',
      group: null,
      lights: [],
      speed: 60,
      size: 100,
      spread: 100,
      direction: 'forward',
      order: 'address',
      blocks: 1,
      wings: 1,
      fadeIn: 0,
      fadeOut: 0,
      duty: 50,
      colors: [],
      angle: 0,
      seed: 0,
      ...more,
    };
  }

  it('the Effects view makes an effect of a kind, and its editor changes it', async () => {
    await show('/effects');
    expect(page.querySelector('lm-effects-view .summary')?.textContent).toContain(
      'Effect 1 is empty',
    );

    // the key of an empty number chooses it, and the kinds to make it are offered
    await press(page.querySelector<HTMLButtonElement>('button[aria-label="Effect 3 key"]'));
    expect(page.querySelector('lm-effects-view .summary')?.textContent).toContain(
      'Effect 3 is empty',
    );
    expect(connection.methods()).not.toContain('SetEffectControl');
    await press(page.querySelector<HTMLButtonElement>('button[aria-label="Effect 1 key"]'));

    await press(button('Intensity'));
    expect(store.effects().map((effect) => effect.number)).toEqual([1]);
    await wait(200);
    const made = connection.last('SetEffect')?.[0] as Effect;
    expect(made).toMatchObject({ number: 1, kind: 'intensity', shape: 'sine', name: 'Sine' });

    const speed = page.querySelector<HTMLInputElement>('#effect-speed')!;
    speed.value = '128';
    speed.dispatchEvent(new Event('change'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).speed).toBe(128);

    // a number out of range is put back as it was
    speed.value = '9000';
    speed.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(speed.value).toBe('128');
  });

  it('the editor chooses how an effect mixes, and rain and fire take their way at first', async () => {
    connection.emit('EffectsChanged', [
      anEffect(1, { kind: 'pixel', shape: 'gradient', colors: ['#ff2000'], blend: '' }),
    ]);
    await show('/effects');
    const blend = page.querySelector<HTMLSelectElement>('#effect-blend')!;
    expect([...blend.options].map((option) => option.textContent?.trim())).toEqual([
      'As usual: paints over',
      'Adds',
      'Masks',
      'Subtracts',
    ]);
    blend.value = 'mask';
    blend.dispatchEvent(new Event('change'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).blend).toBe('mask');
    expect(page.querySelector('#effect-blend')?.getAttribute('title')).toContain(
      'white keeps, black takes out',
    );

    // rain falls to the front of the stage at first, fire rises to its back
    const shape = page.querySelector<HTMLSelectElement>('#effect-shape')!;
    expect([...shape.options].map((option) => option.value)).toContain('fire');
    shape.value = 'rain';
    shape.dispatchEvent(new Event('change'));
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({
      shape: 'rain',
      angle: 90,
      blend: 'mask',
    });

    // a movement cannot mask: it goes back to mixing as usual
    const kind = page.querySelector<HTMLSelectElement>('#effect-kind')!;
    kind.value = 'movement';
    kind.dispatchEvent(new Event('change'));
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({ kind: 'movement', blend: '' });
  });

  it('a movement can be drawn point by point, made wider or turned, and any effect can bounce', async () => {
    connection.emit('EffectsChanged', [anEffect(1, { kind: 'movement', shape: 'circle' })]);
    await show('/effects');
    expect(page.querySelector('#effect-width')).not.toBeNull();
    expect(page.querySelector('#effect-rotation')).not.toBeNull();
    expect(page.querySelector('lm-effect-path')).toBeNull();

    const shape = page.querySelector<HTMLSelectElement>('#effect-shape')!;
    shape.value = 'drawn';
    shape.dispatchEvent(new Event('change'));
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({
      shape: 'drawn',
      points: [0, -50, 50, 0, 0, 50, -50, 0], // a diamond to start from
    });
    await fixture.whenStable();
    expect(page.querySelectorAll('lm-effect-path .point').length).toBe(4);

    const width = page.querySelector<HTMLInputElement>('#effect-width')!;
    width.value = '60';
    width.dispatchEvent(new Event('change'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).width).toBe(60);

    const run = page.querySelector<HTMLSelectElement>('#effect-run')!;
    run.value = 'bounce';
    run.dispatchEvent(new Event('change'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).run).toBe('bounce');

    const times = page.querySelector<HTMLInputElement>('#effect-times')!;
    times.value = '1000';
    times.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(times.value).toBe('0'); // beyond 999: back to what it was
  });

  it('an intensity can move the zoom between its lowest and highest, taking over or adding', async () => {
    connection.emit('EffectsChanged', [anEffect(1, { blend: 'mask' })]);
    await show('/effects');
    expect(page.querySelector('#effect-attribute')).not.toBeNull();
    expect(page.querySelector('[aria-label^="Where the bottom of the wave"]')).toBeNull();

    const moves = page.querySelector<HTMLSelectElement>('#effect-attribute')!;
    moves.value = 'zoom';
    moves.dispatchEvent(new Event('change'));
    await wait(200);
    // a mask is not for an attribute: it goes back to the usual way
    expect(connection.last('SetEffect')?.[0]).toMatchObject({ attribute: 'zoom', blend: '' });
    await fixture.whenStable();
    expect(
      [...page.querySelectorAll<HTMLOptionElement>('#effect-blend option')].map(
        (option) => option.value,
      ),
    ).toEqual(['', 'add']);

    const high = page.querySelector<HTMLInputElement>('[aria-label^="Where the top of the wave"]')!;
    high.value = '70';
    high.dispatchEvent(new Event('change'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).high).toBe(70);

    // a color moves no attribute
    const kind = page.querySelector<HTMLSelectElement>('#effect-kind')!;
    kind.value = 'color';
    kind.dispatchEvent(new Event('change'));
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({ kind: 'color', attribute: '' });
  });

  it('an effect gets layers of its own, each changed apart, and any of them can follow the sound', async () => {
    connection.emit('EffectsChanged', [
      anEffect(1, { kind: 'color', shape: 'fade', name: 'Wash' }),
    ]);
    await show('/effects');
    expect(page.querySelectorAll('lm-effect-editor button.layer').length).toBe(1);

    await press(button('+ Layer'));
    await wait(200);
    const added = connection.last('SetEffect')?.[0] as Effect;
    expect(added.layers?.length).toBe(1);
    expect(added.layers?.[0]).toMatchObject({ kind: 'color', number: 1 });
    connection.emit('EffectsChanged', [added]);
    await fixture.whenStable();

    // layer 2 is shown: the effect's own fields stay over the tabs, its speed is a share of the effect's
    const layers = [...page.querySelectorAll<HTMLButtonElement>('lm-effect-editor button.layer')];
    expect(layers.map((one) => one.getAttribute('aria-pressed'))).toEqual(['false', 'true']);
    expect(page.querySelector<HTMLInputElement>('#effect-name')?.value).toBe('Wash');
    const factor = page.querySelector<HTMLSelectElement>('#effect-speed-factor')!;
    factor.value = '2';
    factor.dispatchEvent(new Event('change'));
    await wait(200);
    const faster = connection.last('SetEffect')?.[0] as Effect;
    expect(faster.layers?.[0].speedFactor).toBe(2);
    expect(faster.name).toBe('Wash'); // the effect itself stays as it was

    // it follows the bass of what the PC plays
    connection.emit('EffectsChanged', [faster]);
    await fixture.whenStable();
    const follows = page.querySelector<HTMLSelectElement>('#effect-follows')!;
    follows.value = 'bass';
    follows.dispatchEvent(new Event('change'));
    await wait(200);
    const following = connection.last('SetEffect')?.[0] as Effect;
    expect(following.layers?.[0].follows).toBe('bass');
    connection.emit('EffectsChanged', [following]);
    await fixture.whenStable();
    expect(page.querySelector('#effect-input')).not.toBeNull();
    expect(page.querySelector('#effect-depth')).not.toBeNull();

    // the layer goes again; the effect itself is shown
    await press(button('Take layer 2 out'));
    await wait(200);
    expect((connection.last('SetEffect')?.[0] as Effect).layers).toEqual([]);
  });

  it('Disabled, the first field under the layers, disables a layer and the effect itself while it has layers', async () => {
    const wash = anEffect(1, {
      kind: 'color',
      shape: 'fade',
      name: 'Wash',
      layers: [anEffect(1, { kind: 'pixel', shape: 'bars', name: '' })],
    });
    connection.emit('EffectsChanged', [wash]);
    await show('/effects');
    const tabs = () => [
      ...page.querySelectorAll<HTMLButtonElement>('lm-effect-editor button.layer'),
    ];
    const disabled = () => page.querySelector<HTMLInputElement>('#effect-disabled');
    const tick = async (on: boolean) => {
      disabled()!.checked = on;
      disabled()!.dispatchEvent(new Event('change'));
      await wait(200);
    };
    await press(tabs()[1]);
    expect(page.querySelector('lm-effect-editor .card .part label')?.textContent).toBe('Disabled');

    await tick(true);
    const off = connection.last('SetEffect')?.[0] as Effect;
    expect([off.disabled ?? false, off.layers?.[0].disabled]).toEqual([false, true]);
    connection.emit('EffectsChanged', [off]);
    await fixture.whenStable();
    expect(tabs()[1].textContent).toContain('Layer 2 (disabled)');
    expect(tabs()[1].classList).toContain('off');
    expect(disabled()!.checked).toBe(true);

    await tick(false);
    expect((connection.last('SetEffect')?.[0] as Effect).layers?.[0].disabled).toBe(false);

    // the effect itself, its layer 1
    await press(tabs()[0]);
    await tick(true);
    expect((connection.last('SetEffect')?.[0] as Effect).disabled).toBe(true);

    // an effect alone has no such field: it is never disabled
    connection.emit('EffectsChanged', [anEffect(1, { name: 'Alone' })]);
    await fixture.whenStable();
    expect(disabled()).toBeNull();
  });

  it('Take layer 1 out: the next layer takes its place, and the only layer out takes the effect out', async () => {
    connection.emit('EffectsChanged', [
      anEffect(1, {
        kind: 'color',
        shape: 'fade',
        name: 'Fade', // the name of its shape: it follows the shape of the layer that takes its place
        speed: 40,
        fadeIn: 2,
        layers: [
          anEffect(1, {
            kind: 'pixel',
            shape: 'bars',
            name: '',
            speedFactor: 2,
            colors: ['#ff0000'],
            disabled: true,
          }),
          anEffect(1, { kind: 'intensity', shape: 'sine', name: '' }),
        ],
      }),
    ]);
    await show('/effects');
    await press(button('Take layer 1 out'));
    await wait(200);
    const promoted = connection.last('SetEffect')?.[0] as Effect;
    expect(promoted).toMatchObject({
      number: 1,
      kind: 'pixel',
      shape: 'bars',
      colors: ['#ff0000'],
      name: 'Bars',
      speed: 40, // the effect's speed, fades and the rest stay
      fadeIn: 2,
      speedFactor: 1,
      disabled: true, // it was disabled, and a layer is left
    });
    expect(promoted.layers?.map((one) => one.kind)).toEqual(['intensity']);

    // a name of its own stays; the only layer out takes the effect out, as Del does
    connection.emit('EffectsChanged', [anEffect(1, { name: 'Alone' })]);
    await fixture.whenStable();
    await press(button('Take layer 1 out'));
    expect(connection.last('DeleteEffect')).toEqual([1]);
  });

  it("the effect's own fields over its layers, each layer's in two columns, each saying what it is for", async () => {
    connection.emit('EffectsChanged', [
      anEffect(1, {
        kind: 'pixel',
        shape: 'bars',
        follows: 'bass',
        layers: [anEffect(1, { kind: 'movement', shape: 'line', name: '' })],
      }),
    ]);
    await show('/effects');
    const names = (selector: string) =>
      [...page.querySelectorAll(selector)].map((part) =>
        [...part.querySelectorAll(':scope > label, :scope > .label')].map((name) =>
          name.textContent?.trim(),
        ),
      );
    // the effect's: its name, fades, speed and how it runs, the same for every layer
    expect(names('lm-effect-editor .effect > .part')).toEqual([
      ['Name', 'Fade (s)'],
      ['Speed (BPM)', 'Runs'],
    ]);
    // the layer's in a card under its tab: what it is at the left, how it runs at the right
    const [what, how] = names('lm-effect-editor .card .fields > .part');
    expect(what).toEqual(
      expect.arrayContaining(['Disabled', 'Kind', 'Shape', 'Lights', 'Size (%)', 'Colors']),
    );
    expect(how).toEqual(
      expect.arrayContaining(['Speed', 'Direction', 'Mixes', 'Starts at (%)', 'Follows']),
    );
    expect([...what, ...how]).not.toContain('Name');
    expect(page.querySelector('lm-effect-editor .card')?.textContent).toContain("The effect's");
    // the preview and, under it, the live values of the run, beside the editor
    expect(
      page.querySelector('lm-effects-view .side lm-effect-preview + lm-effect-live'),
    ).not.toBeNull();
    expect(page.querySelector('lm-effect-live h4')?.textContent).toBe('Live');

    // every name of a field has a tooltip, and so has every field with an id
    for (const name of page.querySelectorAll(
      'lm-effect-editor .part > label, lm-effect-editor .label',
    ))
      expect(name.getAttribute('title'), name.textContent ?? '').toBeTruthy();
    for (const field of page.querySelectorAll('lm-effect-editor .part > [id]'))
      expect(field.getAttribute('title'), field.id).toBeTruthy();
    for (const field of page.querySelectorAll('lm-effect-editor .pair > label'))
      expect(field.getAttribute('title'), field.textContent ?? '').toBeTruthy();
    // Size, Kind and the angle say what they do for the kind shown
    expect(page.querySelector('#effect-size')?.getAttribute('title')).toContain('pattern');
    expect(page.querySelector('#effect-kind')?.getAttribute('title')).toContain('stage plan');
    expect(page.querySelector('#effect-duty')?.getAttribute('title')).toContain('bar');
    for (const live of page.querySelectorAll('lm-effect-live lm-fader, lm-effect-live button'))
      expect(live.getAttribute('title')).toBeTruthy();

    // the sentences under the live values, beside Disabled and under the fields are gone
    const words = page.querySelector('lm-effects-view .edit')?.textContent ?? '';
    expect(words).not.toContain('this run only');
    expect(words).not.toContain('the preview still shows it');
    expect(words).not.toContain('A pattern lies on the stage plan');
    expect(page.querySelector('lm-effect-editor .explain')).toBeNull();

    // a pattern has no spread for the sound to change
    const changes = page.querySelector<HTMLSelectElement>('#effect-changes')!;
    expect([...changes.options].map((option) => option.value)).toEqual(['level', 'size']);

    // the movement of the layer: its speed a share of the effect's, the angle of a line, no colors
    await press([...page.querySelectorAll<HTMLButtonElement>('lm-effect-editor button.layer')][1]);
    expect(page.querySelector('#effect-speed-factor')).not.toBeNull();
    expect(page.querySelector('#effect-angle')?.getAttribute('title')).toContain('pans only');
    expect(page.querySelector('#effect-size')?.getAttribute('title')).toContain('range');
    expect(page.querySelector('#effect-colors')).toBeNull();
  });

  it('a new movement goes around a center of its own, which a press on the preview moves', async () => {
    await show('/effects');
    await press(button('Movement'));
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({
      kind: 'movement',
      centerPan: 50,
      centerTilt: 50,
    });

    // the square of the heads' range: 200 pixels, 8 from the edges of the preview
    const canvas = page.querySelector<HTMLCanvasElement>('lm-effect-preview canvas')!;
    expect(canvas.classList).toContain('movable');
    const real = canvas.getBoundingClientRect.bind(canvas);
    canvas.getBoundingClientRect = () =>
      ({
        left: 0,
        top: 0,
        right: 216,
        bottom: 216,
        width: 216,
        height: 216,
        x: 0,
        y: 0,
        toJSON: () => ({}),
      }) as DOMRect;
    canvas.dispatchEvent(
      new MouseEvent('pointerdown', { bubbles: true, button: 0, clientX: 58, clientY: 158 }),
    );
    canvas.dispatchEvent(new MouseEvent('pointerup', { bubbles: true }));
    canvas.getBoundingClientRect = real;
    await wait(200);
    expect(connection.last('SetEffect')?.[0]).toMatchObject({
      kind: 'movement',
      centerPan: 25,
      centerTilt: 75,
    });
  });

  it('the key of an effect starts and stops it, its fader moves like a fader, and the desk tells how it runs', async () => {
    connection.emit('EffectsChanged', [anEffect(2, { name: 'Pulse' })]);
    await show('/effects');

    await press(page.querySelector<HTMLButtonElement>('button[aria-label="Effect 2 key"]'));
    expect(connection.last('SetEffectControl')).toEqual([2, 'toggle', 0]);

    store.setEffectLevel(2, 128);
    await wait(40);
    const [number, control, value] = connection.last('SetEffectControl') as [
      number,
      string,
      number,
    ];
    expect([number, control]).toEqual([2, 'level']);
    expect(value).toBeCloseTo(50.2, 1);

    connection.emit('EffectPlaybackChanged', {
      number: 2,
      running: true,
      level: 255,
      speed: 60,
      size: 100,
      spread: 100,
      fading: false,
      phase: 0.5,
      bpm: 60,
      changed: false,
    });
    await fixture.whenStable();
    expect(page.querySelector('button[aria-label="Effect 2 key"]')?.classList).toContain('level-3');
    // the fader this page moved a moment ago keeps the page's level
    expect(store.effectPlaybacks().get(2)?.level).toBe(128);
  });

  it('the Effects view says when a sequence plays an effect whose fader is down, and its key is lit', async () => {
    connection.emit('EffectsChanged', [anEffect(2, { name: 'Pulse' })]);
    await show('/effects');
    store.chosenEffect.set(2);
    connection.emit('EffectPlaybackChanged', {
      number: 2,
      running: true,
      level: 0,
      played: 200,
      speed: 60,
      size: 100,
      spread: 100,
      fading: false,
      phase: 0.5,
      bpm: 60,
      changed: false,
    });
    await fixture.whenStable();
    expect(page.querySelector('lm-effects-view .summary')?.textContent).toContain(
      ', played by a sequence.',
    );
    expect(page.querySelector('button[aria-label="Effect 2 key"]')?.classList).toContain('level-3');
  });

  it('on the Stage view a light in a running effect shows a change at once and keeps it a sixth of a second', async () => {
    await planWith(stageLight(1, 'Par', 1, 'D', '#ffffff', 2, 2));
    connection.emit('EffectsChanged', [
      anEffect(1, { name: 'Pulse', shape: 'pulse', lights: [1], speed: 120 }),
    ]);
    connection.emit('EffectPlaybackChanged', {
      number: 1,
      running: true,
      level: 255,
      speed: 120,
      size: 100,
      spread: 100,
      fading: false,
      phase: 0,
      bpm: 120,
      changed: false,
    });
    await show('/stage');
    const start = performance.now() + 1000; // after the looks the plan has shown so far
    let now = start;
    const clock = vi.spyOn(performance, 'now').mockImplementation(() => now);
    // the desk program's playback at a moment, and the lens the plan shows then
    const at = async (ms: number, level: number): Promise<string> => {
      now = start + ms;
      connection.emit('PlaybackChanged', {
        ...connection.playback,
        effectLevels: { channels: [1], levels: [level] },
      });
      await fixture.whenStable();
      return lenses(1)[0];
    };
    try {
      const dark = await at(0, 0);
      expect(await at(200, 0)).toBe(dark);
      // a short flash comes: it shows at once, whenever it comes ...
      const lit = await at(300, 255);
      expect(lit).not.toBe(dark);
      // ... and stays a sixth of a second on the screen, though it is over sooner
      expect(await at(390, 0)).toBe(lit);
      expect(await at(470, 0)).toBe(dark);
      expect(await at(800, 255)).toBe(lit);
    } finally {
      clock.mockRestore();
    }
  });

  it('a key of an effect that is not there says so and sends nothing', async () => {
    store.toggleEffect(7);
    await fixture.whenStable();
    expect(store.notice()).toContain('There is no effect 7 yet');
    expect(connection.methods()).not.toContain('SetEffectControl');
  });

  it('the channels show what the running effects give, as the desk program mixes them', async () => {
    connection.emit('PlaybackChanged', {
      ...connection.playback,
      effectLevels: { channels: [1, 6], levels: [200, 90] },
    });
    await fixture.whenStable();
    expect(store.shownChannels()[0]).toBe(200);
    expect(store.shownChannels()[5]).toBe(90);
    expect(store.output()[0]).toBe(200);

    connection.emit('PlaybackChanged', { ...connection.playback, effectLevels: null });
    await fixture.whenStable();
    expect(store.shownChannels()[0]).toBe(0);
  });

  it('Settings shows effect keys in the independents and a row of effect faders on the main view', async () => {
    connection.emit('EffectsChanged', [anEffect(1, { name: 'Circle' })]);
    const settings = TestBed.inject(DeskSettings);
    settings.setEffectKeys(2);
    settings.setEffectRows(1);
    await show('/memories');
    await show('/');
    await until(() => !!page.querySelector('lm-main-view lm-effect-section'));
    await fixture.whenStable();

    const key = page.querySelector<HTMLButtonElement>(
      'button[aria-label="Independent 21, effect 1, Circle"]',
    );
    expect(key).toBeTruthy();
    await press(key);
    expect(connection.last('SetEffectControl')).toEqual([1, 'toggle', 0]);
    expect(
      page.querySelectorAll('lm-main-view lm-effect-section lm-fader-strip').length,
    ).toBeGreaterThan(0);

    // Edit binds an effect key to another effect
    await press(button('Edit the channels, memories, effects and sounds of the independent keys'));
    const field = page.querySelector<HTMLInputElement>(
      'input[aria-label="Effect of independent key 21"]',
    )!;
    field.value = '5';
    field.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(connection.last('SetEffectIndependent')).toEqual([1, 5]);
  });

  it('every effect key, effect key of the independents and the Effects view has a shortcut', () => {
    for (const id of [
      'view.effects',
      'effect.1',
      'effect.64',
      'ind.effect.32',
      'page.effect.2',
      'effects.keep',
      'effects.reset',
    ]) {
      expect(actionWithId(id)).toBeTruthy();
    }
    expect(ACTION_GROUPS).toContain('Effect keys');
  });

  // ---------------------------------------------------------------- sounds

  it('Copy and Del work on the effects of the row on Main too', async () => {
    connection.emit('EffectsChanged', [anEffect(2, { name: 'Pulse' })]);
    TestBed.inject(DeskSettings).setEffectRows(1);
    await show('/memories');
    await show('/');
    await until(() => !!page.querySelector('lm-main-view lm-effect-section'));
    await fixture.whenStable();

    const key = (number: number) =>
      page.querySelector<HTMLButtonElement>(
        `lm-effect-section button[aria-label="Effect ${number} key"]`,
      )!;
    await press(button('Copy memory'));
    await press(key(2));
    await press(key(4));
    expect(connection.last('CopyEffect')).toEqual([2, 4]);
    await press(button('Delete memory'));
    await press(key(2));
    expect(connection.last('DeleteEffect')).toEqual([2]);
    expect(connection.methods()).not.toContain('SetEffectControl');
  });

  it('the Effects view has Copy and Del beside its row, General at the right, and a copy made there is chosen', async () => {
    connection.emit('EffectsChanged', [anEffect(2, { name: 'Pulse' })]);
    await show('/effects');
    await until(() => !!page.querySelector('lm-effects-view lm-record-section'));
    const keys = [...page.querySelectorAll('lm-effects-view lm-record-section button')].map(
      (item) => item.getAttribute('aria-label'),
    );
    expect(keys).toEqual(['Copy effect', 'Delete effect']);
    // General at the far right, as on Main but without the solo keys: Clear, and Rate with its tempo, which the
    // effects run at
    expect(
      [...page.querySelectorAll('lm-effects-view .top > *')].map((part) =>
        part.tagName.toLowerCase(),
      ),
    ).toEqual(['lm-effect-section', 'lm-record-section', 'lm-general-section']);
    expect(
      [...page.querySelectorAll('lm-effects-view lm-general-section button')].map((item) =>
        item.getAttribute('data-action'),
      ),
    ).toEqual(['master.clear', 'master.rate', 'master.tempo']);
    const key = (number: number) =>
      page.querySelector<HTMLButtonElement>(
        `lm-effects-view button[aria-label="Effect ${number} key"]`,
      )!;
    await press(button('Copy effect'));
    await press(key(2));
    await press(key(5));
    expect(connection.last('CopyEffect')).toEqual([2, 5]);
    expect(store.chosenEffect()).toBe(5);
    await press(button('Delete effect'));
    await press(key(2));
    expect(connection.last('DeleteEffect')).toEqual([2]);
    expect(connection.methods()).not.toContain('SetEffectControl');
  });
});
