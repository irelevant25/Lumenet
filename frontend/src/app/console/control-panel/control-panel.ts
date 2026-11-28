import { Component, computed, input, output } from '@angular/core';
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
 * of a matrix, what a clock shows), and the MIDI controls and shortcuts of its keys and faders. Every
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

  protected set(change: Partial<ConsoleControl>): void {
    this.changed.emit(change);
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
