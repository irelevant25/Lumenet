import { Component, computed, inject, input, output } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { MAX_LEVEL } from '../../desk/desk-types';
import { noteInOneLine } from '../../desk/notes';
import { channelLabel } from '../../desk/universes';
import { KEY_TARGETS, target as makeTarget, TargetKind, UNNUMBERED } from '../console';
import type { ConsoleTarget } from '../console';

/** A choice of a list: its value and what it says. */
interface Choice {
  readonly value: string;
  readonly text: string;
}

/**
 * What a control drives, chosen in its settings: the kind (a memory, a group of lights, a key of the
 * desk ...) and which one of it, from what the project has: memories with their notes, the groups and
 * lights of the stage plan, the effects, sounds and pages by their names. A button of a channel also
 * has the level it puts the channel at.
 */
@Component({
  selector: 'lm-target-field',
  styleUrl: './target-field.css',
  templateUrl: './target-field.html',
})
export class TargetField {
  readonly target = input.required<ConsoleTarget>();
  /** The kinds it may be, with their names. */
  readonly kinds = input.required<readonly { kind: TargetKind; name: string }[]>();
  /** What the field is called, like "Drives" or "Row 2". */
  readonly label = input('Drives');
  /** A field of its own for each, unique in the page: "target-12-0". */
  readonly fieldId = input.required<string>();
  /** True for a button: a channel then has the level it puts it at. */
  readonly withLevel = input(false);
  readonly changed = output<ConsoleTarget>();

  protected readonly store = inject(DeskStore);

  /** True when there is one of the kind to choose: a numbered one, or which key of the desk. */
  protected readonly chooses = computed(
    () => this.target().kind === 'key' || !UNNUMBERED.has(this.target().kind),
  );
  protected readonly listed = computed(() => this.target().kind !== 'channel');

  /** The ones of the kind to choose from: of memories, effects and sounds as many as this device shows (Settings), and the one chosen. */
  protected readonly choices = computed<readonly Choice[]>(() => {
    const store = this.store;
    switch (this.target().kind) {
      case 'memory':
      case 'sequence':
        return range(Math.max(store.shownMemories(), this.target().number)).map((number) => ({
          value: String(number),
          text: `${number}  ${noteInOneLine(store.memoryNotes()[number - 1] ?? '')}`.trimEnd(),
        }));
      case 'group':
        return withNone(
          store
            .stage()
            .groups.map((group) => ({
              value: String(group.id),
              text: group.name || `Group ${group.id}`,
            })),
          'No group: make one on the Fixtures view',
        );
      case 'fixture':
        return withNone(
          store.stage().lights.map((light) => ({
            value: String(light.id),
            text: `${light.name || 'Light'} (${channelLabel(light.address)})`,
          })),
          'No light: put one on the Stage view',
        );
      case 'effect':
      case 'effect-speed':
      case 'effect-size':
      case 'effect-spread':
        return range(Math.max(store.shownEffects(), this.target().number)).map((number) => ({
          value: String(number),
          text: `${number}  ${store.effectsByNumber().get(number)?.name ?? '(none yet)'}`,
        }));
      case 'sound':
        return range(Math.max(store.shownSounds(), this.target().number)).map((number) => ({
          value: String(number),
          text: `${number}  ${store.soundsByNumber().get(number)?.name ?? '(none yet)'}`,
        }));
      case 'key':
        return KEY_TARGETS.map((key) => ({ value: key.key, text: key.name }));
      case 'page':
        return store.consolePlan().pages.map((page, index) => ({
          value: String(index + 1),
          text: page.name || `Page ${index + 1}`,
        }));
      default:
        return [];
    }
  });

  /** The choice the target has now. */
  protected readonly chosen = computed(() =>
    this.target().kind === 'key' ? this.target().key : String(this.target().number),
  );

  protected onKind(event: Event): void {
    const kind = (event.target as HTMLSelectElement).value as TargetKind;
    this.changed.emit(this.first(kind));
  }

  protected onChoice(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const target = this.target();
    this.changed.emit(
      target.kind === 'key' ? { ...target, key: value } : { ...target, number: Number(value) },
    );
  }

  protected onChannel(event: Event): void {
    const number = Math.round(Number((event.target as HTMLInputElement).value));
    if (Number.isFinite(number) && number >= 1 && number <= this.store.channelCount())
      this.changed.emit({ ...this.target(), number });
  }

  protected onLevel(event: Event): void {
    const value = Math.round(Number((event.target as HTMLInputElement).value));
    if (Number.isFinite(value) && value >= 1 && value <= MAX_LEVEL)
      this.changed.emit({ ...this.target(), value });
  }

  // The first one of a kind that the project has: what a target that changes its kind starts as.
  private first(kind: TargetKind): ConsoleTarget {
    const store = this.store;
    switch (kind) {
      case 'group':
        return makeTarget(kind, store.stage().groups[0]?.id ?? 0);
      case 'fixture':
        return makeTarget(kind, store.stage().lights[0]?.id ?? 0);
      case 'effect':
      case 'effect-speed':
      case 'effect-size':
      case 'effect-spread':
        return makeTarget(kind, store.effects()[0]?.number ?? 1);
      case 'sound':
        return makeTarget(kind, store.sounds()[0]?.number ?? 1);
      case 'key':
        return makeTarget(kind, 0, { key: KEY_TARGETS[0].key });
      default:
        return makeTarget(kind, 1);
    }
  }
}

function range(count: number): number[] {
  return Array.from({ length: count }, (_, index) => index + 1);
}

// A list that has nothing in it says why; a light or a group that is gone (0) is "none".
function withNone(choices: Choice[], empty: string): Choice[] {
  return choices.length > 0
    ? [{ value: '0', text: '(none)' }, ...choices]
    : [{ value: '0', text: empty }];
}
