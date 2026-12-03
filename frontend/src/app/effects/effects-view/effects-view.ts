import { Component, computed, inject, linkedSignal } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import {
  EFFECT_KINDS,
  effectLights,
  effectSummary,
  layerAsEffect,
  newEffect,
  scaledByLive,
} from '../effect-shapes';
import { EffectKind } from '../effects';
import { EffectEditor } from '../effect-editor/effect-editor';
import { EffectLive } from '../effect-live/effect-live';
import { EffectPreviewPanel } from '../effect-preview/effect-preview';
import { EffectSection } from '../effect-section/effect-section';
import { RecordSection } from '../../shared/record-section/record-section';
import { GeneralSection } from '../../main/general-section/general-section';

/**
 * The Effects view: the effects with their faders and keys at the top, as on the main view, with Record
 * and General (Clear, Rate and its tempo) beside them; under
 * them the effect chosen by its name: its live speed, size and spread, the editor of the effect
 * itself, and a preview of one cycle of it. An empty number offers the four kinds to make one.
 */
@Component({
  imports: [
    EffectEditor,
    EffectLive,
    EffectPreviewPanel,
    EffectSection,
    GeneralSection,
    RecordSection,
  ],
  selector: 'lm-effects-view',
  styleUrl: './effects-view.css',
  templateUrl: './effects-view.html',
})
export class EffectsView {
  protected readonly store = inject(DeskStore);
  protected readonly kinds = EFFECT_KINDS;

  protected readonly chosen = this.store.chosenEffect;
  protected readonly effect = computed(() => this.store.effectsByNumber().get(this.chosen()));
  protected readonly playback = computed(() => this.store.effectPlaybacks().get(this.chosen()));
  /** The layer the editor and the preview show: the effect itself (0) again when another is chosen. */
  protected readonly layer = linkedSignal(() => {
    this.chosen();
    return 0;
  });
  /**
   * The layer shown, as an effect of its own for the preview, and how fast it runs against the effect.
   * While the effect has a run, a layer's size and spread are as its live ones scale them (layer 1
   * takes the live values in the preview itself).
   */
  protected readonly previewed = computed(
    () => {
      const effect = this.effect();
      if (!effect) return undefined;
      const layer = this.layer();
      const shown = layerAsEffect(effect, layer);
      const playback = this.playback();
      return layer === 0 || !playback
        ? shown
        : {
            ...shown,
            size: scaledByLive(shown.size, playback.size, effect.size),
            spread: scaledByLive(shown.spread, playback.spread, effect.spread),
          };
    },
    { equal: (a, b) => a === b || JSON.stringify(a) === JSON.stringify(b) },
  );
  protected readonly factor = computed(() => {
    const layer = this.layer();
    return layer === 0 ? 1 : (this.effect()?.layers?.[layer - 1]?.speedFactor ?? 1);
  });

  /** One sentence about the effect that is chosen. */
  protected readonly summary = computed(() => {
    if (!this.store.effectsKnown())
      return 'The desk program does not know effects yet: start the newest Lumenet.';
    const effect = this.effect();
    if (!effect)
      return `Effect ${this.chosen()} is empty. Choose a kind to make it, or another effect by its name.`;
    const playback = this.playback();
    const lights = effectLights(effect, this.store.stage()).length;
    const state = !playback?.running
      ? 'out'
      : playback.fading
        ? 'fading'
        : playback.level === 0 && (playback.played ?? 0) > 0
          ? 'played by a sequence'
          : 'running';
    const said = effectSummary(effect, lights, playback?.bpm ?? effect.speed);
    return `Effect ${effect.number}, ${effect.name || 'without a name'}: ${said.charAt(0).toLowerCase()}${said.slice(1)}, ${state}.`;
  });

  /** Makes an effect of a kind under the chosen number, on every light that can do it. */
  protected make(kind: EffectKind): void {
    this.store.setEffect(newEffect(this.chosen(), kind, this.store.stage()));
  }
}
