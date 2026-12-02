import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { OUTPUT_MARK, SoundInputChoice, nameOf, namesOutput, sourceText } from '../sound-to-light';

/**
 * A choice of the sound the desk program hears, as a Sound to light names it: an input of the PC (its
 * default first), or what the PC plays on an output. The PC's inputs and outputs are asked for when it
 * is shown; one named that the PC does not have now is offered as it is, "not on this PC".
 */
@Component({
  selector: 'lm-sound-input-select',
  styleUrl: './sound-input-select.css',
  templateUrl: './sound-input-select.html',
})
export class SoundInputSelect implements OnInit {
  private readonly store = inject(DeskStore);
  /** The input as a Sound to light names it: '' the PC's default input, OUTPUT_MARK and a name an output. */
  readonly value = input.required<string>();
  /** The id of the select, for its label. */
  readonly selectId = input.required<string>();
  readonly disabled = input(false);
  readonly changed = output<string>();

  private readonly choices = signal<readonly SoundInputChoice[]>([]);
  protected readonly inputs = computed(() => this.choices().filter((choice) => !choice.output));
  protected readonly outputs = computed(() => this.choices().filter((choice) => choice.output));
  protected readonly outputMark = OUTPUT_MARK;
  protected readonly defaultInputText = computed(() => defaultText(this.inputs()));
  protected readonly defaultOutputText = computed(() => defaultText(this.outputs()));
  /** The input or output named, in words, while the PC does not have it now; null while it does. */
  protected readonly missing = computed(() => {
    const named = this.value();
    const name = nameOf(named);
    const there = namesOutput(named) ? this.outputs() : this.inputs();
    return name === '' || there.some((choice) => choice.name === name) ? null : sourceText(named);
  });

  ngOnInit(): void {
    void this.store.soundInputs().then((choices) => this.choices.set(choices));
  }

  protected onChange(event: Event): void {
    this.changed.emit((event.target as HTMLSelectElement).value);
  }
}

/** The first choice of a list of the PC's inputs or outputs: its default, by name once the PC said it. */
function defaultText(choices: readonly SoundInputChoice[]): string {
  const chosen = choices.find((choice) => choice.default);
  return chosen ? `The PC's default (${chosen.name})` : "The PC's default";
}
