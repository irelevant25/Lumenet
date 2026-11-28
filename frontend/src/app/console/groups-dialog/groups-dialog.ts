import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { DialogDismiss } from '../../shared/dialog-dismiss';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import {
  MAX_GROUPS,
  MAX_LABEL,
  groupNameProblem,
  groupsOf,
  withGroup,
  withGroupRenamed,
  withoutGroup,
} from '../console';

/**
 * The window of Groups in the Console view: every group of buttons by its name, in a field of its
 * own. A new name goes into every button and clock of the group at once; ✕ takes the group away
 * (its buttons and clocks are in none then); + Group makes one, named "Group 3" until it is renamed.
 * Each change goes to the console at once, as a change of its settings does, and Undo takes it back.
 */
@Component({
  imports: [DialogDismiss, LampButton],
  selector: 'lm-groups-dialog',
  styleUrl: './groups-dialog.css',
  templateUrl: './groups-dialog.html',
})
export class GroupsDialog {
  private readonly store = inject(DeskStore);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly maxLabel = MAX_LABEL;
  protected readonly maxGroups = MAX_GROUPS;
  protected readonly groups = computed(() => groupsOf(this.store.consolePlan()));
  /** Why the last new name was not taken; empty after one that was. */
  protected readonly problem = signal('');

  /** How many buttons and clocks each group has, in words: "3 buttons, 1 clock". */
  protected readonly uses = computed(() => {
    const counts = new Map<string, { buttons: number; clocks: number }>();
    for (const control of this.store.consolePlan().pages.flatMap((page) => page.controls)) {
      if (control.group === '') continue;
      const count = counts.get(control.group) ?? { buttons: 0, clocks: 0 };
      if (control.kind === 'clock') count.clocks++;
      else count.buttons++;
      counts.set(control.group, count);
    }
    return new Map(
      this.groups().map((group) => {
        const count = counts.get(group) ?? { buttons: 0, clocks: 0 };
        const parts = [
          count.buttons > 0 ? `${count.buttons} button${count.buttons === 1 ? '' : 's'}` : '',
          count.clocks > 0 ? `${count.clocks} clock${count.clocks === 1 ? '' : 's'}` : '',
        ].filter((part) => part !== '');
        return [group, parts.length > 0 ? parts.join(', ') : 'empty'];
      }),
    );
  });

  open(): void {
    this.problem.set('');
    this.dialog().nativeElement.showModal();
  }

  /** A group's field changed (left, or Enter): its new name, if no other group has it. */
  protected rename(from: string, event: Event): void {
    const field = event.target as HTMLInputElement;
    const to = field.value.trim();
    if (to === from) return;
    const plan = this.store.consolePlan();
    const problem = groupNameProblem(plan, to, from);
    if (problem !== null) {
      this.problem.set(problem);
      field.value = from;
      return;
    }
    this.problem.set('');
    this.store.setConsole(withGroupRenamed(plan, from, to));
  }

  protected remove(name: string): void {
    this.problem.set('');
    this.store.setConsole(withoutGroup(this.store.consolePlan(), name));
  }

  /** + Group: a new group, "Group 3", with its field chosen for its name. */
  protected add(): void {
    const plan = this.store.consolePlan();
    const groups = groupsOf(plan);
    if (groups.length >= MAX_GROUPS) return;
    let number = groups.length + 1;
    while (groups.includes(`Group ${number}`)) number++;
    this.problem.set('');
    this.store.setConsole(withGroup(plan, `Group ${number}`));
    afterNextRender(
      () => {
        const fields = this.dialog().nativeElement.querySelectorAll<HTMLInputElement>('input');
        fields[fields.length - 1]?.select();
      },
      { injector: this.injector },
    );
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }
}
