import { StageLight } from '../desk/desk-types';
import {
  EFFECT_FOLLOWS,
  EFFECT_SHAPES,
  FIRST_POINTS,
  SPEED_PLACES,
  attributeChannel,
  effectBlends,
  layerAsEffect,
  effectLights,
  effectSummary,
  fitsKind,
  flashesPerSecond,
  newEffect,
  speedAt,
  speedPlace,
  speedText,
} from './effect-shapes';
import { Effect, EffectPlayback, effectLamp, withEffectLevels } from './effects';

const light = (id: number, channels: string, more: Partial<StageLight> = {}): StageLight => ({
  id,
  name: `Light ${id}`,
  address: id * 10,
  channels,
  color: null,
  x: id,
  y: 2,
  angle: 0,
  shape: 'round',
  width: 1,
  depth: 1,
  ...more,
});

// A PAR, a head, a hazer, a pixel bar and a head with a color wheel from the library.
const plan = {
  lights: [
    light(1, 'DRGB'),
    light(2, 'PTD'),
    light(3, 'XX'),
    light(4, 'RGBRGB'),
    light(5, 'PTDX', { type: 7 }),
  ],
  groups: [{ id: 9, name: 'Heads', lights: [2, 5] }],
  types: [
    {
      id: 7,
      maker: 'Maker',
      model: 'Spot',
      mode: '4-channel',
      source: 'maker/spot',
      channels: [
        { name: 'Pan', code: 'P' },
        { name: 'Tilt', code: 'T' },
        { name: 'Dimmer', code: 'D' },
        {
          name: 'Color wheel',
          code: 'X',
          ranges: [{ from: 0, to: 9, label: 'Red', color: '#ff0000' }],
        },
      ],
    },
  ],
};

describe('effects on the page', () => {
  it('a new effect takes the first shape of its kind and every light that can do it', () => {
    const movement = newEffect(3, 'movement', plan);
    expect(movement).toMatchObject({
      number: 3,
      name: 'Circle',
      shape: 'circle',
      lights: [2, 5],
      speed: 15,
      size: 30,
      spread: 0,
      centerPan: 50, // around a center of its own, the middle of the heads' range
      centerTilt: 50,
    });
    expect(newEffect(4, 'intensity', plan)).toMatchObject({ centerPan: null, centerTilt: null });
    expect(newEffect(4, 'intensity', plan).lights).toEqual([1, 2, 4, 5]); // the hazer gives no light
    expect(newEffect(5, 'color', plan).lights).toEqual([1, 4, 5]); // the head of the library turns its color wheel
    expect(newEffect(6, 'pixel', plan)).toMatchObject({ shape: 'gradient', colors: ['#ff2000'] });
  });

  it('a light fits a kind as the desk program sees it', () => {
    expect(fitsKind(plan.lights[0], 'movement', plan)).toBe(false);
    expect(fitsKind(plan.lights[1], 'color', plan)).toBe(false); // a head of letters without colors
    expect(fitsKind(plan.lights[2], 'intensity', plan)).toBe(false);
    expect(fitsKind(plan.lights[3], 'pixel', plan)).toBe(true);
  });

  it('the lights of an effect are those of its group, or those it names that are still there', () => {
    const effect = { ...newEffect(1, 'movement', plan), lights: [2, 99] };
    expect(effectLights(effect, plan).map((item) => item.id)).toEqual([2]);
    expect(effectLights({ ...effect, group: 9 }, plan).map((item) => item.id)).toEqual([2, 5]);
  });

  it('the live speed fader goes evenly in octaves, and back again', () => {
    expect(speedPlace(0.5)).toBe(0);
    expect(speedPlace(600)).toBe(SPEED_PLACES);
    expect(speedPlace(60) - speedPlace(30)).toBe(speedPlace(120) - speedPlace(60));
    // a place is about 0.7 % of the speed: back within 1 %
    for (const bpm of [1, 7.5, 30, 120, 400])
      expect(Math.abs(speedAt(speedPlace(bpm)) / bpm - 1)).toBeLessThan(0.01);
    expect(speedText(120)).toBe('120 BPM');
    expect(speedText(2.5)).toBe('2.5 BPM');
  });

  it('say how many times a second an effect can flash, for the Stage view', () => {
    const intensity: Effect = newEffect(1, 'intensity', plan);
    expect(flashesPerSecond(intensity, 240)).toBe(4);
    expect(
      flashesPerSecond(
        { ...intensity, kind: 'color', shape: 'chase', colors: ['#ff0000', '#00ff00', '#0000ff'] },
        60,
      ),
    ).toBe(3);
    expect(flashesPerSecond({ ...intensity, kind: 'color', shape: 'rainbow' }, 600)).toBe(0); // the colors run, nothing flashes
    expect(flashesPerSecond({ ...intensity, kind: 'pixel', shape: 'bars', size: 25 }, 60)).toBe(4); // four bars pass a cell each cycle
    expect(flashesPerSecond(newEffect(2, 'movement', plan), 600)).toBe(0);

    // the patterns of Effects 2
    const pixel = newEffect(3, 'pixel', plan);
    expect(flashesPerSecond({ ...pixel, shape: 'wipe', colors: ['#ff0000'] }, 60)).toBe(2); // in and out
    expect(
      flashesPerSecond({ ...pixel, shape: 'wipe', colors: ['#f00', '#0f0', '#00f'] }, 60),
    ).toBe(3);
    expect(flashesPerSecond({ ...pixel, shape: 'checker' }, 60)).toBe(2);
    expect(flashesPerSecond({ ...pixel, shape: 'fire' }, 60)).toBe(4);
    expect(flashesPerSecond({ ...pixel, shape: 'spiral', size: 50 }, 60)).toBe(2);
  });

  it('the movements of Effects 2 are offered, and a new effect runs in a loop at its full shape', () => {
    expect(EFFECT_SHAPES.movement.map((item) => item.shape).slice(-4)).toEqual([
      'square',
      'triangle',
      'lissajous',
      'drawn',
    ]);
    expect(newEffect(1, 'movement', plan)).toMatchObject({
      width: 100,
      height: 100,
      rotation: 0,
      run: 'loop',
      times: 0,
      offset: 0,
      panSwings: 3,
      tiltSwings: 2,
    });
    expect(FIRST_POINTS.length).toBe(8); // a diamond of four points
  });

  it('an intensity can move an attribute of the lights that have its channel', () => {
    const channels = [
      { name: 'Pan', code: 'P' },
      { name: 'Zoom', code: 'X' },
      { name: 'Zoom fine', code: 'F' },
      { name: 'Prism', code: 'X' },
      { name: 'Prism rotation', code: 'X' },
      { name: 'Shutter', code: 'S' },
      { name: 'Gobo wheel', code: 'X' },
      { name: 'Gobo spin', code: 'X' },
    ];
    expect(attributeChannel(channels, 'zoom')).toBe(1);
    expect(attributeChannel(channels, 'prism')).toBe(4); // its rotation before the prism
    expect(attributeChannel(channels, 'strobe')).toBe(5);
    expect(attributeChannel(channels, 'gobo')).toBe(6);
    expect(attributeChannel(channels, 'goborotation')).toBe(7);
    expect(attributeChannel(channels, 'iris')).toBe(-1);
    // a rotating gobo wheel chooses the gobos; the rotation is the channel of its own beside it
    const turning = [
      { name: 'Rotating Gobo Wheel', code: 'X' },
      { name: 'Gobo Rotation', code: 'X' },
      { name: 'Static Gobo Wheel', code: 'X' },
    ];
    expect(attributeChannel(turning, 'goborotation')).toBe(1);
    expect(attributeChannel(turning, 'gobo')).toBe(2);
    expect(attributeChannel(turning.slice(0, 1), 'goborotation')).toBe(0);

    // the head of the library has a color wheel but no zoom; a light of letters has a strobe at S
    expect(fitsKind(plan.lights[4], 'intensity', plan, 'zoom')).toBe(false);
    expect(fitsKind(light(8, 'DS'), 'intensity', plan, 'strobe')).toBe(true);
    expect(fitsKind(plan.lights[0], 'intensity', plan, 'strobe')).toBe(false);

    const zoom: Effect = { ...newEffect(1, 'intensity', plan), attribute: 'zoom' };
    expect(effectBlends('intensity', 'zoom').map((item) => item.blend)).toEqual(['', 'add']);
    expect(flashesPerSecond(zoom, 600)).toBe(0); // a zoom does not flash on the screen
    expect(effectSummary(zoom, 2)).toBe(
      'An intensity (sine) moving the zoom on 2 lights at 60 BPM',
    );
  });

  it('a layer is previewed as an effect of its own at its share of the speed, and flashes count', () => {
    const effect: Effect = {
      ...newEffect(2, 'pixel', plan),
      speed: 200,
      run: 'bounce',
      layers: [{ ...newEffect(2, 'intensity', plan), speedFactor: 4, name: '' }],
    };
    expect(layerAsEffect(effect, 0)).toBe(effect);
    expect(layerAsEffect(effect, 1)).toMatchObject({
      number: 2,
      kind: 'intensity',
      speed: 600, // 800 is more than an effect can run: the fastest
      run: 'bounce',
      layers: [],
    });
    // the intensity layer at 4 times 200 BPM flashes 13.3 times a second
    expect(flashesPerSecond(effect, 200)).toBeCloseTo(13.33, 1);
    // a layer that is switched off flashes nothing; the effect's own layer off leaves its layers
    const layerOff = { ...effect, layers: [{ ...effect.layers![0], disabled: true }] };
    expect(flashesPerSecond(layerOff, 200)).toBe(flashesPerSecond({ ...effect, layers: [] }, 200));
    expect(flashesPerSecond({ ...effect, disabled: true }, 200)).toBeCloseTo(13.33, 1);
    expect(EFFECT_FOLLOWS.map((item) => item.follows)).toEqual([
      '',
      'level',
      'bass',
      'mid',
      'treble',
      'beat',
    ]);
  });

  it('every kind mixes as usual first, a movement can add, the others also mask or subtract', () => {
    expect(effectBlends('movement').map((item) => item.blend)).toEqual(['', 'add']);
    expect(effectBlends('pixel').map((item) => item.blend)).toEqual([
      '',
      'add',
      'mask',
      'subtract',
    ]);
    expect(effectBlends('intensity')[0].label).toBe('As usual: the higher wins');
    expect(newEffect(1, 'color', plan).blend).toBe('');
    expect(EFFECT_SHAPES.pixel.map((item) => item.shape)).toEqual([
      'gradient',
      'ripple',
      'plasma',
      'rainbow',
      'bars',
      'sparkle',
      'wipe',
      'checker',
      'spiral',
      'fire',
      'rain',
    ]);
  });

  it('the running effects give their channels what the desk program reports', () => {
    expect(withEffectLevels([1, 2, 3, 4], { channels: [2, 4, 9], levels: [200, 0, 50] })).toEqual([
      1, 200, 3, 0,
    ]);
    expect(withEffectLevels([1, 2], null)).toEqual([1, 2]);
  });

  it('the key of an effect is faint without an effect, half when it is out, full while it runs', () => {
    const effect = newEffect(1, 'color', plan);
    const playback: EffectPlayback = {
      number: 1,
      running: true,
      level: 255,
      speed: 10,
      size: 100,
      spread: 100,
      fading: false,
      phase: 0,
      bpm: 10,
      changed: false,
    };
    expect(effectLamp(undefined, undefined)).toBe(1);
    expect(effectLamp(effect, undefined)).toBe(2);
    expect(effectLamp(effect, playback)).toBe(3);
    expect(effectSummary(effect, 3)).toBe('A color (rainbow) on 3 lights at 10 BPM');
  });
});
