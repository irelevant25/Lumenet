import { Component, computed, inject, input, model } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { StageLight } from '../../desk/desk-types';
import {
  EFFECT_ATTRIBUTES,
  EFFECT_CHANGES,
  EFFECT_FOLLOWS,
  EFFECT_KINDS,
  EFFECT_ORDERS,
  EFFECT_RUNS,
  EFFECT_SHAPES,
  FIRST_POINTS,
  SHAPE_ANGLES,
  SPEED_FACTORS,
  effectBlends,
  fitsKind,
  kindLabel,
  newEffect,
  shapeLabel,
} from '../effect-shapes';
import {
  EFFECT_NAME_LENGTH,
  Effect,
  EffectAttribute,
  EffectKind,
  EffectOrder,
  MAX_EFFECT_COLORS,
  MAX_EFFECT_LAYERS,
  MAX_EFFECT_SWINGS,
  MAX_EFFECT_TIMES,
  MIN_EFFECT_POINTS,
} from '../effects';
import { EffectPath } from '../effect-path/effect-path';
import { EFFECT_TIPS, blendTip, kindTip, sizeTip } from '../effect-tips';
import { SoundInputSelect } from '../../sounds/sound-input-select/sound-input-select';
import { channelLabel } from '../../desk/universes';

/** The fields that belong to the effect, not to a layer: a change of them on a layer goes to the effect. */
const EFFECT_FIELDS: ReadonlySet<string> = new Set([
  'name',
  'speed',
  'fadeIn',
  'fadeOut',
  'run',
  'times',
  'layers',
]);

/**
 * The editor of an effect and of its layers: the effect's name, speed, fades and how it runs, and for
 * the effect itself (layer 1) and each layer its kind and shape, the lights it works on (a group, or
 * lights of the plan), its size, spread, direction, order, blocks and wings, how it mixes, what of the
 * sound it follows, and what its shape needs besides (a duty, colors, an angle, a center, a point, the
 * points of a drawn movement). A layer runs at a share of the effect's speed. Every change is stored
 * at once (the store sends quick changes together); nothing while the stack is live.
 */
@Component({
  imports: [EffectPath, SoundInputSelect],
  selector: 'lm-effect-editor',
  // the form it shares with the sound editor, and what only an effect has
  styleUrls: ['../../shared/editor-form.css', './effect-editor.css'],
  templateUrl: './effect-editor.html',
})
export class EffectEditor {
  protected readonly store = inject(DeskStore);
  readonly effect = input.required<Effect>();
  /** The layer the editor works on: 0 the effect itself, 1 to 3 its layers. */
  readonly layer = model(0);

  protected readonly kinds = EFFECT_KINDS;
  protected readonly orders = EFFECT_ORDERS;
  protected readonly runs = EFFECT_RUNS;
  protected readonly attributes = EFFECT_ATTRIBUTES;
  protected readonly followsChoices = EFFECT_FOLLOWS;
  /** What the sound can change: not the spread of a pattern, which has none (unless it was chosen). */
  protected readonly changesChoices = computed(() =>
    EFFECT_CHANGES.filter(
      (item) =>
        item.changes !== 'spread' || this.kind() !== 'pixel' || this.value().changes === 'spread',
    ),
  );
  protected readonly speedFactors = SPEED_FACTORS;
  protected readonly maxSwings = MAX_EFFECT_SWINGS;
  protected readonly maxTimes = MAX_EFFECT_TIMES;
  protected readonly nameLength = EFFECT_NAME_LENGTH;
  protected readonly locked = this.store.live;

  protected readonly layers = computed(() => this.effect().layers ?? []);
  /** The layer shown, kept within those the effect has. */
  protected readonly at = computed(() => Math.min(this.layer(), this.layers().length));
  /** The effect itself, or the layer of it, that the fields show and change. */
  protected readonly current = computed<Effect>(() => {
    const at = this.at();
    const effect = this.effect();
    return at === 0 ? effect : { ...this.layers()[at - 1], number: effect.number };
  });
  /** The effect and its layers, in words, for the buttons that choose them. */
  protected readonly layerNames = computed(() =>
    [this.effect(), ...this.layers()].map(
      (one) => `${kindLabel(one.kind)}: ${shapeLabel(one.kind, one.shape).toLowerCase()}`,
    ),
  );
  protected readonly canAddLayer = computed(() => this.layers().length < MAX_EFFECT_LAYERS);
  /** True when the layer shown is switched off. */
  protected readonly currentOff = computed(() => this.layerOff(this.at()));

  protected readonly shapes = computed(() => EFFECT_SHAPES[this.current().kind]);
  protected readonly groups = computed(() => this.store.stage().groups);
  protected readonly usesGroup = computed(() => this.current().group != null);
  /** What an intensity moves: '' the brightness. */
  protected readonly attribute = computed<EffectAttribute>(() =>
    this.current().kind === 'intensity' ? (this.current().attribute ?? '') : '',
  );
  /** The lights of the plan that can do what the effect does, by address. */
  protected readonly fitting = computed(() => {
    const plan = this.store.stage();
    return plan.lights
      .filter((light) => fitsKind(light, this.current().kind, plan, this.attribute()))
      .sort((a, b) => a.address - b.address);
  });

  private readonly kind = computed(() => this.current().kind);
  private readonly shape = computed(() => this.current().shape);
  /** Spread, order, blocks and wings: for lights in a run, not for a pattern, which lies on the plan. */
  protected readonly inRun = computed(() => this.kind() !== 'pixel');
  protected readonly dutyShown = computed(
    () => this.shape() === 'pulse' || this.shape() === 'bars',
  );
  protected readonly angleShown = computed(
    () =>
      (this.kind() === 'movement' && this.shape() === 'line') ||
      (this.kind() === 'pixel' &&
        ['gradient', 'bars', 'rainbow', 'wipe', 'fire', 'rain'].includes(this.shape())),
  );
  /** How it mixes: '' as its kind does. */
  protected readonly blend = computed(() => this.current().blend ?? '');
  protected readonly blends = computed(() => effectBlends(this.kind(), this.attribute()));
  protected readonly attributeShown = computed(() => this.kind() === 'intensity');
  /** An intensity on an attribute: between where its wave puts the channel. */
  protected readonly rangeShown = computed(() => this.attribute() !== '');
  /** A movement that adds goes around where the head is taken already: it has no center of its own. */
  protected readonly centerShown = computed(
    () => this.kind() === 'movement' && this.blend() === '',
  );
  protected readonly pointShown = computed(
    () => this.kind() === 'pixel' && (this.shape() === 'ripple' || this.shape() === 'spiral'),
  );
  protected readonly colorsShown = computed(
    () =>
      (this.kind() === 'color' && this.shape() !== 'rainbow') ||
      (this.kind() === 'pixel' && this.shape() !== 'rainbow'),
  );
  protected readonly randomShown = computed(
    () =>
      this.current().order === 'random' ||
      ['random', 'sparkle', 'fire', 'rain'].includes(this.shape()),
  );
  /** A movement: its shape can be wider than high, and turned (a line has its angle). */
  protected readonly movement = computed(() => this.kind() === 'movement');
  protected readonly rotationShown = computed(() => this.movement() && this.shape() !== 'line');
  protected readonly swingsShown = computed(() => this.movement() && this.shape() === 'lissajous');
  protected readonly drawn = computed(() => this.movement() && this.shape() === 'drawn');
  protected readonly points = computed(() => this.current().points ?? []);
  /** The values of the fields of Effects 2, from an older desk program that does not send them. */
  protected readonly value = computed(() => {
    const current = this.current();
    const effect = this.effect();
    return {
      width: current.width ?? 100,
      height: current.height ?? 100,
      rotation: current.rotation ?? 0,
      panSwings: current.panSwings ?? 3,
      tiltSwings: current.tiltSwings ?? 2,
      run: effect.run ?? 'loop',
      times: effect.times ?? 0,
      offset: current.offset ?? 0,
      smooth: current.smooth ?? false,
      low: current.low ?? 0,
      high: current.high ?? 100,
      speedFactor: current.speedFactor ?? 1,
      follows: current.follows ?? '',
      input: current.input ?? '',
      changes: current.changes ?? 'level',
      depth: current.depth ?? 100,
    };
  });

  /** The tooltips: what each field is for, some of them by the kind and shape shown. */
  protected readonly tips = EFFECT_TIPS;
  protected readonly kindTip = computed(() => kindTip(this.kind()));
  protected readonly sizeTip = computed(() => sizeTip(this.kind(), this.attribute()));
  protected readonly blendTip = computed(() => blendTip(this.kind(), this.attribute()));
  protected readonly dutyTip = computed(() =>
    this.shape() === 'bars' ? EFFECT_TIPS.bars : EFFECT_TIPS.pulse,
  );
  protected readonly angleTip = computed(() =>
    this.kind() === 'movement' ? EFFECT_TIPS.line : EFFECT_TIPS.angle,
  );
  protected readonly colorsTip = computed(() =>
    this.kind() === 'pixel' ? EFFECT_TIPS.pixelColors : EFFECT_TIPS.colors,
  );
  protected readonly maxColors = MAX_EFFECT_COLORS;

  protected address(light: StageLight): string {
    return channelLabel(light.address);
  }

  // ---------------------------------------------------------------- the layers

  protected chooseLayer(at: number): void {
    this.layer.set(at);
  }

  /** A new layer of the kind of the effect, on every light that can do it, adding on top of the layers under it. */
  protected addLayer(): void {
    const effect = this.effect();
    if (this.locked() || !this.canAddLayer()) return;
    const made = { ...newEffect(effect.number, effect.kind, this.store.stage()), name: '' };
    this.updateEffect({ layers: [...this.layers(), made] });
    this.layer.set(this.layers().length + 1);
  }

  /**
   * Takes the layer shown out; the one before it is shown, and an effect left alone is on again. Layer 1 is the
   * effect itself: its next layer takes its place, with everything it has, and the effect keeps its number,
   * name (one after its shape follows the new shape), speed, fades, runs and times; the new layer 1 runs at
   * the effect's speed. Without other layers the effect goes, as Del takes it out.
   */
  protected removeLayer(): void {
    const at = this.at();
    if (this.locked()) return;
    const effect = this.effect();
    const layers = this.layers();
    if (at > 0) {
      const rest = layers.filter((_, index) => index !== at - 1);
      this.updateEffect(rest.length === 0 ? { layers: rest, disabled: false } : { layers: rest });
      this.layer.set(at - 1);
      return;
    }
    if (layers.length === 0) {
      this.store.deleteEffect(effect.number);
      return;
    }
    const [next, ...rest] = layers;
    const named = effect.name === shapeLabel(effect.kind, effect.shape) || effect.name === '';
    this.store.setEffect({
      ...next,
      number: effect.number,
      name: named ? shapeLabel(next.kind, next.shape) : effect.name,
      speed: effect.speed,
      fadeIn: effect.fadeIn,
      fadeOut: effect.fadeOut,
      run: effect.run,
      times: effect.times,
      speedFactor: 1,
      layers: rest,
      disabled: rest.length > 0 && next.disabled === true,
    });
    this.layer.set(0);
  }

  /** True when layer `at` (0: the effect itself) is switched off; an effect alone never is. */
  protected layerOff(at: number): boolean {
    const layers = this.layers();
    if (layers.length === 0) return false;
    return (at === 0 ? this.effect().disabled : layers[at - 1]?.disabled) === true;
  }

  /** Disabled: the layer shown stays in the effect as it is, but gives nothing while the effect plays. */
  protected onDisabled(event: Event): void {
    if (this.layers().length === 0) return;
    this.update({ disabled: (event.target as HTMLInputElement).checked });
  }

  protected onSpeedFactor(event: Event): void {
    const factor = Number((event.target as HTMLSelectElement).value);
    if (SPEED_FACTORS.some((item) => item.factor === factor)) this.update({ speedFactor: factor });
  }

  // ---------------------------------------------------------------- the fields

  protected onName(event: Event): void {
    const field = event.target as HTMLInputElement;
    const name = field.value.trim().slice(0, EFFECT_NAME_LENGTH);
    field.value = name;
    this.update({ name });
  }

  /** Another kind: its first shape; the lights stay (those that cannot do it are passed over). */
  protected onKind(event: Event): void {
    const kind = (event.target as HTMLSelectElement).value as EffectKind;
    const current = this.current();
    // a movement goes around a center of its own at first, as a new one does
    const center =
      kind === 'movement' && current.kind !== 'movement' && current.centerPan == null
        ? { centerPan: 50, centerTilt: 50 }
        : {};
    // a way of mixing the new kind does not have goes back to the usual one; only an intensity moves an attribute
    const attribute = kind === 'intensity' ? this.attribute() : '';
    // a pattern has no spread for the sound to change: it changes the level
    const changes =
      kind === 'pixel' && current.changes === 'spread' ? { changes: 'level' as const } : {};
    const blend = effectBlends(kind, attribute).some((item) => item.blend === this.blend())
      ? {}
      : { blend: '' as const };
    this.update({
      kind,
      shape: EFFECT_SHAPES[kind][0].shape,
      ...this.renamed(kind, EFFECT_SHAPES[kind][0].shape),
      ...center,
      ...blend,
      ...changes,
      attribute,
    });
  }

  /** What an intensity moves: the lights stay (those without the channel are passed over), a way of mixing it does not have goes back to the usual one. */
  protected onAttribute(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const attribute = EFFECT_ATTRIBUTES.find((item) => item.attribute === value)?.attribute ?? '';
    const blend = effectBlends('intensity', attribute).some((item) => item.blend === this.blend())
      ? {}
      : { blend: '' as const };
    this.update({ attribute, ...blend });
  }

  protected onShape(event: Event): void {
    const shape = (event.target as HTMLSelectElement).value;
    // rain falls to the front, fire rises to the back, unless the angle was set already
    const angle =
      this.kind() === 'pixel' && this.current().angle === 0 && SHAPE_ANGLES[shape] != null
        ? { angle: SHAPE_ANGLES[shape] }
        : {};
    // a drawn movement starts as a diamond, unless it has points already
    const points =
      this.kind() === 'movement' &&
      shape === 'drawn' &&
      this.points().length < MIN_EFFECT_POINTS * 2
        ? { points: [...FIRST_POINTS] }
        : {};
    this.update({ shape, ...this.renamed(this.kind(), shape), ...angle, ...points });
  }

  protected onRun(event: Event): void {
    this.update({
      run: (event.target as HTMLSelectElement).value === 'bounce' ? 'bounce' : 'loop',
    });
  }

  protected onSmooth(event: Event): void {
    this.update({ smooth: (event.target as HTMLInputElement).checked });
  }

  protected onPoints(points: number[]): void {
    this.update({ points });
  }

  protected onBlend(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const known = this.blends().find((item) => item.blend === value);
    this.update({ blend: known?.blend ?? '' });
  }

  protected onFollows(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.update({ follows: EFFECT_FOLLOWS.find((item) => item.follows === value)?.follows ?? '' });
  }

  protected onInput(input: string): void {
    this.update({ input });
  }

  protected onChanges(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.update({
      changes: EFFECT_CHANGES.find((item) => item.changes === value)?.changes ?? 'level',
    });
  }

  // An effect still called by its shape ("Circle", as it was made) is called by its new shape; a layer has no name.
  private renamed(kind: EffectKind, shape: string): Partial<Effect> {
    if (this.at() > 0) return {};
    const effect = this.effect();
    return effect.name === shapeLabel(effect.kind, effect.shape) || effect.name === ''
      ? { name: shapeLabel(kind, shape) }
      : {};
  }

  protected useLights(): void {
    this.update({ group: null });
  }

  protected useGroup(): void {
    const first = this.groups()[0];
    if (first) this.update({ group: first.id });
  }

  protected onGroup(event: Event): void {
    this.update({ group: Number((event.target as HTMLSelectElement).value) });
  }

  protected toggleLight(id: number, event: Event): void {
    const on = (event.target as HTMLInputElement).checked;
    const others = this.current().lights.filter((light) => light !== id);
    this.update({ lights: on ? [...others, id] : others });
  }

  protected allLights(): void {
    this.update({ lights: this.fitting().map((light) => light.id) });
  }

  protected noLights(): void {
    this.update({ lights: [] });
  }

  /**
   * A number typed into a field: taken over when it is a number within the range, rounded to
   * `digits` places after the point; otherwise the field shows what the effect has again.
   */
  protected onNumber(key: NumberKey, event: Event, min: number, max: number, digits = 0): void {
    const field = event.target as HTMLInputElement;
    const value = Number(field.value.trim().replace(',', '.'));
    if (field.value.trim() === '' || !Number.isFinite(value) || value < min || value > max) {
      const shown = this.value() as Record<string, unknown>;
      const from = EFFECT_FIELDS.has(key) ? this.effect() : this.current();
      field.value = String(from[key] ?? shown[key] ?? '');
      return;
    }
    const factor = 10 ** digits;
    this.update({ [key]: Math.round(value * factor) / factor } as Partial<Effect>);
  }

  protected onDirection(event: Event): void {
    this.update({
      direction: (event.target as HTMLSelectElement).value === 'back' ? 'back' : 'forward',
    });
  }

  protected onOrder(event: Event): void {
    this.update({ order: (event.target as HTMLSelectElement).value as EffectOrder });
  }

  /** A movement around a center of its own (the middle of the range at first), or around where each head points. */
  protected onCenter(event: Event): void {
    const own = (event.target as HTMLInputElement).checked;
    this.update(own ? { centerPan: 50, centerTilt: 50 } : { centerPan: null, centerTilt: null });
  }

  /** A ripple from a point of its own (the middle of the stage at first), or from the middle of its lights. */
  protected onPoint(event: Event): void {
    const own = (event.target as HTMLInputElement).checked;
    const plan = this.store.stage();
    this.update(
      own ? { pointX: plan.width / 2, pointY: plan.depth / 2 } : { pointX: null, pointY: null },
    );
  }

  protected onColor(index: number, event: Event): void {
    const colors = [...this.current().colors];
    colors[index] = (event.target as HTMLInputElement).value.toLowerCase();
    this.update({ colors });
  }

  protected addColor(): void {
    const colors = this.current().colors;
    if (colors.length < MAX_EFFECT_COLORS)
      this.update({ colors: [...colors, colors.length % 2 === 0 ? '#ff2000' : '#2060ff'] });
  }

  protected removeColor(index: number): void {
    this.update({ colors: this.current().colors.filter((_, other) => other !== index) });
  }

  /** Another random order and other random shapes. */
  protected newSeed(): void {
    this.update({ seed: Math.floor(Math.random() * 1_000_000) + 1 });
  }

  protected leave(event: Event): void {
    (event.target as HTMLElement).blur();
  }

  // A change of the layer shown; what belongs to the effect (its name, speed, fades, how it runs) goes to the effect.
  private update(change: Partial<Effect>): void {
    if (this.locked()) return;
    const at = this.at();
    if (at === 0) {
      this.store.setEffect({ ...this.effect(), ...change });
      return;
    }
    const own: Partial<Effect> = {};
    const layer: Partial<Effect> = {};
    for (const [key, value] of Object.entries(change))
      (EFFECT_FIELDS.has(key) ? own : layer)[key as keyof Effect] = value as never;
    const effect = this.effect();
    this.store.setEffect({
      ...effect,
      ...own,
      layers: this.layers().map((one, index) => (index === at - 1 ? { ...one, ...layer } : one)),
    });
  }

  private updateEffect(change: Partial<Effect>): void {
    if (this.locked()) return;
    this.store.setEffect({ ...this.effect(), ...change });
  }
}

/** The fields of an effect that are typed as numbers. */
type NumberKey =
  | 'speed'
  | 'size'
  | 'spread'
  | 'blocks'
  | 'wings'
  | 'fadeIn'
  | 'fadeOut'
  | 'duty'
  | 'angle'
  | 'centerPan'
  | 'centerTilt'
  | 'pointX'
  | 'pointY'
  | 'width'
  | 'height'
  | 'rotation'
  | 'panSwings'
  | 'tiltSwings'
  | 'times'
  | 'offset'
  | 'low'
  | 'high'
  | 'depth';
