import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import {
  BAR_COUNTS,
  OUTPUT_MARK,
  nameOf,
  namesOutput,
  sourceText,
} from '../../sounds/sound-to-light';
import type { SoundInputChoice } from '../../sounds/sound-to-light';
import { STANDARD_KEY_COLORS } from '../../desk/key-colors';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { ControlKeys } from '../control-keys/control-keys';
import { TargetField } from '../target-field/target-field';
import {
  ALL_UNITS,
  BUTTON_TARGETS,
  DEFAULT_SWATCHES,
  FADER_TARGETS,
  KIND_NAMES,
  LIGHT_TARGETS,
  MAX_COLORS,
  MAX_FADERS,
  MAX_LABEL,
  fits,
  matrixPlace,
  target as makeTarget,
} from '../console';
import type { ConsoleControl, ConsolePage, ConsoleTarget } from '../console';

/**
 * The settings of the control chosen while the console is laid out, in the panel at the right of the
 * Console view: its label and color (none for a matrix, whose keys have the colors of their columns),
 * what it drives, and what its kind has besides (how a button acts and its group, the rows and colors
 * of a matrix, what a clock shows and whether a click and a hold work it, the sound input or output of a
 * Sound to light and whether its tempo counts, the beats a button of the beat flashes on), and the MIDI controls
 * and shortcuts of its keys and faders. Every
 * change goes out at once, as what changed (`changed`): the view puts it into the control as the
 * console has it then. The + beside a group asks the view for a new one (`groupAsked`).
 */
@Component({
  host: {
    role: 'complementary',
    '[attr.aria-label]': "'Settings of the ' + kindName().toLowerCase()",
  },
  imports: [ControlKeys, LampButton, TargetField],
  selector: 'lm-control-panel',
  styleUrl: './control-panel.css',
  templateUrl: './control-panel.html',
})
export class ControlPanel {
  readonly control = input.required<ConsoleControl>();
  /** The page it is on: a matrix grows only where there is room. */
  readonly page = input.required<ConsolePage>();
  /** The names of the groups of buttons in the console, to choose from. */
  readonly groups = input<readonly string[]>([]);
  /** The Sound to light controls of the console, for a button of the beat to follow. */
  readonly soundToLights = input<readonly { id: number; name: string }[]>([]);
  readonly changed = output<Partial<ConsoleControl>>();
  readonly copied = output<void>();
  readonly removed = output<void>();
  readonly closed = output<void>();
  /** The + beside the group: a new group, whose name the view asks for, for this control. */
  readonly groupAsked = output<void>();

  protected readonly buttonTargets = BUTTON_TARGETS;
  protected readonly faderTargets = FADER_TARGETS;
  protected readonly lightTargets = LIGHT_TARGETS;
  protected readonly colors = STANDARD_KEY_COLORS;
  protected readonly maxLabel = MAX_LABEL;
  protected readonly maxFaders = MAX_FADERS;

  private readonly store = inject(DeskStore);

  /** The beats a button of the beat can flash on. */
  protected readonly beatsEvery = [
    { every: 1, name: 'Every beat' },
    { every: 2, name: 'Every 2nd beat' },
    { every: 4, name: 'Every 4th beat' },
  ] as const;

  /** The sound inputs and outputs of the PC, for a Sound to light: asked for when one is chosen. */
  protected readonly inputChoices = signal<readonly SoundInputChoice[]>([]);
  protected readonly inputs = computed(() =>
    this.inputChoices().filter((choice) => !choice.output),
  );
  protected readonly outputs = computed(() =>
    this.inputChoices().filter((choice) => choice.output),
  );
  protected readonly outputMark = OUTPUT_MARK;
  protected readonly barCounts = BAR_COUNTS;
  protected readonly defaultInputText = computed(() => defaultText(this.inputs()));
  protected readonly defaultOutputText = computed(() => defaultText(this.outputs()));
  /** The input or output the settings name, in words, while it is not among those of the PC now; null while it is. */
  protected readonly missingInput = computed(() => {
    const named = this.control().input;
    const name = nameOf(named);
    const there = namesOutput(named) ? this.outputs() : this.inputs();
    return name === '' || there.some((choice) => choice.name === name) ? null : sourceText(named);
  });
  /** A button of the beat names a Sound to light that the console has. */
  protected readonly followsOne = computed(() =>
    this.soundToLights().some((music) => music.id === this.control().music),
  );

  protected readonly kindName = computed(() => KIND_NAMES[this.control().kind]);
  protected readonly id = computed(() => `control-${this.control().id}`);
  /** A button of a key of the desk or of a page presses it: it neither toggles nor flashes. */
  protected readonly presses = computed(() =>
    ['key', 'page'].includes(this.control().targets[0]?.kind ?? ''),
  );
  protected readonly canAddRow = computed(() =>
    this.matrixFits(this.control().targets.length + 1, this.control().colors.length),
  );
  protected readonly canAddColor = computed(
    () =>
      this.control().colors.length < MAX_COLORS &&
      this.matrixFits(this.control().targets.length, this.control().colors.length + 1),
  );

  constructor() {
    // A Sound to light chosen: the inputs of the PC, once for it.
    const music = computed(() => (this.control().kind === 'music' ? this.control().id : null));
    effect(() => {
      if (music() !== null) untracked(() => void this.loadInputs());
    });
  }

  protected set(change: Partial<ConsoleControl>): void {
    this.changed.emit(change);
  }

  protected onTick(field: 'click' | 'hold' | 'tempo', event: Event): void {
    this.set({ [field]: (event.target as HTMLInputElement).checked });
  }

  protected onEvery(event: Event): void {
    this.set({ every: Number((event.target as HTMLSelectElement).value) });
  }

  protected onMusic(event: Event): void {
    this.set({ music: Number((event.target as HTMLSelectElement).value) });
  }

  protected onInput(event: Event): void {
    this.set({ input: (event.target as HTMLSelectElement).value });
  }

  private async loadInputs(): Promise<void> {
    this.inputChoices.set(await this.store.soundInputs());
  }

  protected onText(field: 'label', event: Event): void {
    this.set({ [field]: (event.target as HTMLInputElement).value.slice(0, MAX_LABEL) });
  }

  protected onGroup(event: Event): void {
    this.set({ group: (event.target as HTMLSelectElement).value });
  }

  protected onColor(event: Event): void {
    this.set({ color: (event.target as HTMLInputElement).value.toLowerCase() });
  }

  protected setTarget(index: number, target: ConsoleTarget): void {
    this.set({ targets: this.control().targets.map((item, at) => (at === index ? target : item)) });
  }

  protected addFader(): void {
    const targets = this.control().targets;
    const last = targets.at(-1);
    const next =
      last && !['master', 'rate', 'sound-volume'].includes(last.kind)
        ? { ...last, number: last.number + 1 }
        : makeTarget('memory', 1);
    this.set({ targets: [...targets, next] });
  }

  protected removeTarget(index: number): void {
    const control = this.control();
    const targets = control.targets.filter((_, at) => at !== index);
    if (control.kind === 'matrix')
      this.set({ targets, ...matrixPlace(control, targets.length, control.colors.length) });
    else this.set({ targets });
  }

  protected addRow(): void {
    const control = this.control();
    const targets = [...control.targets, makeTarget('group', 0)];
    this.set({ targets, ...matrixPlace(control, targets.length, control.colors.length) });
  }

  protected addColor(): void {
    const control = this.control();
    const unused = DEFAULT_SWATCHES.find(
      (swatch) => !control.colors.some((color) => color.color === swatch.color),
    );
    const colors = [...control.colors, unused ?? DEFAULT_SWATCHES[0]];
    this.set({ colors, ...matrixPlace(control, control.targets.length, colors.length) });
  }

  protected removeColor(index: number): void {
    const control = this.control();
    const colors = control.colors.filter((_, at) => at !== index);
    this.set({ colors, ...matrixPlace(control, control.targets.length, colors.length) });
  }

  protected setSwatch(index: number, field: 'name' | 'color', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.set({
      colors: this.control().colors.map((swatch, at) =>
        at === index
          ? {
              ...swatch,
              [field]: field === 'color' ? value.toLowerCase() : value.slice(0, MAX_LABEL),
            }
          : swatch,
      ),
    });
  }

  /** What a clock can show of the time, in the order it shows it. */
  protected readonly units = [
    { unit: 'h', name: 'Hours' },
    { unit: 'm', name: 'Minutes' },
    { unit: 's', name: 'Seconds' },
  ] as const;

  protected hasUnit(unit: string): boolean {
    return (this.control().units || ALL_UNITS).includes(unit);
  }

  /** A unit of a clock on or off; the last one that is on stays. */
  protected toggleUnit(unit: string): void {
    const now = this.control().units || ALL_UNITS;
    const next = [...ALL_UNITS]
      .filter((each) => (each === unit ? !now.includes(each) : now.includes(each)))
      .join('');
    if (next !== '') this.set({ units: next });
  }

  protected onMinutes(event: Event): void {
    const minutes = Number((event.target as HTMLInputElement).value);
    if (Number.isFinite(minutes) && minutes > 0)
      this.set({ seconds: Math.min(24 * 3600, Math.max(1, Math.round(minutes * 60))) });
  }

  // True when a matrix of so many rows and colors has room on its page where it stands.
  private matrixFits(rows: number, colors: number): boolean {
    const control = this.control();
    return (
      rows <= MAX_FADERS &&
      colors >= 1 &&
      fits(this.page(), matrixPlace(control, rows, colors), control.id)
    );
  }
}

/** The first choice of a list of the PC's inputs or outputs: its default, by name once the PC said it. */
function defaultText(choices: readonly SoundInputChoice[]): string {
  const chosen = choices.find((choice) => choice.default);
  return chosen ? `The PC's default (${chosen.name})` : "The PC's default";
}
