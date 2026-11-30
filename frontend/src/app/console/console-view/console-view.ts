import {
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { ConfirmDialog } from '../../shared/confirm-dialog/confirm-dialog';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { MeasuredWidth } from '../../shared/measured-width';
import { ConsoleButton } from '../console-button/console-button';
import { ConsoleClock } from '../console-clock/console-clock';
import { ConsoleMusic } from '../console-music/console-music';
import { ConsoleKnob } from '../console-knob/console-knob';
import { ConsoleMatrix } from '../console-matrix/console-matrix';
import { ConsolePad } from '../console-pad/console-pad';
import { ConsoleSlider } from '../console-slider/console-slider';
import { ControlPanel } from '../control-panel/control-panel';
import { GroupsDialog } from '../groups-dialog/groups-dialog';
import { NewGroupDialog } from '../new-group-dialog/new-group-dialog';
import { PagePanel } from '../page-panel/page-panel';
import {
  COLUMNS,
  CONTROL_KINDS,
  MAX_PAGES,
  ROWS,
  fits,
  freeSpot,
  groupNameProblem,
  groupsOf,
  newControl,
  nextControlId,
  withAdded,
  withControl,
  withGroup,
  withoutControl,
} from '../console';
import type { ConsoleControl, ConsolePlan, Place } from '../console';

/** How far a pointer goes before a press on a control becomes a drag. */
const DRAG_PX = 4;
/** The room left under the grid, in pixels. */
const BOTTOM_PX = 10;

/** A control being dragged or resized while the console is laid out. */
interface Drag {
  readonly id: number;
  readonly pointer: number;
  readonly x: number;
  readonly y: number;
  /** The square of the control that the pointer took, from its top left square. */
  readonly within: { readonly x: number; readonly y: number };
  readonly resize: boolean;
  moved: boolean;
}

/**
 * The Console view: pages of controls on a grid of 16 by 10 squares, laid out by the owner for playing
 * a show live (see console.ts and DeskStore's console layer). The page keys show the pages. Clear is
 * the desk's Clear; Groups names the groups of buttons, makes them and takes them away. EDIT lays
 * the console out: the grid shows its squares, a control is dragged to another place or by its corner
 * to another size, a click shows its settings in the panel at the right, and with no control chosen
 * the panel has the page and the kinds of controls to add. A page with controls is deleted only after
 * a question. The grid fits the window on a PC and a tablet; on a phone its squares stay big enough
 * for a finger, and it scrolls sideways.
 */
@Component({
  host: {
    '[class.editing]': 'editing()',
    '[class.phone]': 'store.phone()',
    '[class.mobile]': 'store.mobile()',
  },
  imports: [
    ConfirmDialog,
    ConsoleButton,
    ConsoleClock,
    ConsoleMusic,
    ConsoleKnob,
    ConsoleMatrix,
    ConsolePad,
    ConsoleSlider,
    ControlPanel,
    GroupsDialog,
    LampButton,
    MeasuredWidth,
    NewGroupDialog,
    PagePanel,
  ],
  selector: 'lm-console-view',
  styleUrl: './console-view.css',
  templateUrl: './console-view.html',
})
export class ConsoleView {
  protected readonly store = inject(DeskStore);

  protected readonly editing = signal(false);
  protected readonly selected = signal<number | null>(null);
  /** What the last try to add or change a control said, when there was no room. */
  protected readonly message = signal('');
  /** The place a control is dragged or resized to, before it is put there. */
  protected readonly moving = signal<{ id: number; place: Place } | null>(null);
  /** The height the grid may have, in pixels: what the window has under the view's keys. */
  protected readonly roomHeight = signal<number | null>(null);

  protected readonly plan = this.store.consolePlan;
  protected readonly pageIndex = this.store.shownConsolePage;
  protected readonly page = computed(() => this.plan().pages[this.pageIndex()] ?? null);
  protected readonly controls = computed(() => this.page()?.controls ?? []);
  protected readonly chosen = computed(
    () => this.controls().find((control) => control.id === this.selected()) ?? null,
  );
  /** The names of the groups of buttons and clocks, for their settings. */
  protected readonly groups = computed<readonly string[]>(() => groupsOf(this.plan()));
  /** The Sound to light controls of the console, for a button of the beat to follow: by label and page. */
  protected readonly soundToLights = computed(() =>
    this.plan().pages.flatMap((page, index) =>
      page.controls
        .filter((control) => control.kind === 'music')
        .map((control) => ({
          id: control.id,
          name: `${control.label || 'Sound to light'} (${page.name || `page ${index + 1}`})`,
        })),
    ),
  );
  protected readonly canEdit = computed(() => this.store.consoleKnown() && !this.store.live());
  /** The squares of the grid, each in its place: the controls lie over them. */
  protected readonly squares = Array.from({ length: COLUMNS * ROWS }, (_, index) => ({
    row: Math.floor(index / COLUMNS) + 1,
    column: (index % COLUMNS) + 1,
  }));
  protected readonly maxPages = MAX_PAGES;

  protected readonly groupsDialog = viewChild.required(GroupsDialog);
  private readonly newGroupDialog = viewChild.required(NewGroupDialog);
  private readonly confirmDialog = viewChild.required(ConfirmDialog);
  private readonly grid = viewChild<ElementRef<HTMLElement>>('grid');
  private readonly room = viewChild<ElementRef<HTMLElement>>('room');
  private readonly destroy = inject(DestroyRef);
  private drag: Drag | null = null;

  constructor() {
    const measure = () => this.measure();
    afterNextRender(() => {
      measure();
      window.addEventListener('resize', measure);
      const observer = typeof ResizeObserver === 'function' ? new ResizeObserver(measure) : null;
      const host = this.room()?.nativeElement.parentElement;
      if (host) observer?.observe(host);
      this.destroy.onDestroy(() => {
        window.removeEventListener('resize', measure);
        observer?.disconnect();
      });
    });
  }

  /** Where a control stands now: where it is being dragged to, or where it is. */
  protected placeOf(control: ConsoleControl): Place {
    const moving = this.moving();
    return moving?.id === control.id ? moving.place : control;
  }

  protected area(control: ConsoleControl): string {
    const place = this.placeOf(control);
    return `${place.y} / ${place.x} / span ${place.height} / span ${place.width}`;
  }

  protected pageName(index: number): string {
    return this.plan().pages[index]?.name || `Page ${index + 1}`;
  }

  protected toggleEdit(): void {
    this.editing.update((on) => !on);
    this.selected.set(null);
    this.message.set('');
  }

  protected showPage(index: number): void {
    this.store.showConsolePage(index);
    this.selected.set(null);
    this.message.set('');
  }

  // ---------------------------------------------------------------- the pages

  protected addPage(): void {
    const plan = this.plan();
    if (plan.pages.length >= MAX_PAGES) return;
    this.put({ ...plan, pages: [...plan.pages, { name: '', controls: [] }] });
    this.showPage(plan.pages.length);
  }

  protected renamePage(name: string): void {
    const index = this.pageIndex();
    const plan = this.plan();
    this.put({
      ...plan,
      pages: plan.pages.map((page, at) => (at === index ? { ...page, name } : page)),
    });
  }

  protected movePage(step: -1 | 1): void {
    const index = this.pageIndex();
    const plan = this.plan();
    const pages = [...plan.pages];
    const to = index + step;
    if (to < 0 || to >= pages.length) return;
    [pages[index], pages[to]] = [pages[to], pages[index]];
    this.put({ ...plan, pages });
    this.showPage(to);
  }

  /** Del of the page: one with controls only after a question; Undo brings it back either way. */
  protected askRemovePage(): void {
    const page = this.page();
    if (!page) return;
    const count = page.controls.length;
    if (count === 0) {
      this.removePage();
      return;
    }
    this.confirmDialog().open(
      `Delete the page ${this.pageName(this.pageIndex())}?`,
      `Its ${count === 1 ? 'control goes' : `${count} controls go`} with it. Undo brings the page back.`,
      'Delete',
      () => this.removePage(),
    );
  }

  private removePage(): void {
    const index = this.pageIndex();
    const plan = this.plan();
    this.put({ ...plan, pages: plan.pages.filter((_, at) => at !== index) });
    this.showPage(Math.max(0, index - 1));
  }

  // ---------------------------------------------------------------- groups

  /** The + beside the group of the chosen control: a new group by its name, and the control in it. */
  protected askGroup(): void {
    this.newGroupDialog().open(
      (name) => groupNameProblem(this.plan(), name),
      (name) => {
        const plan = withGroup(this.plan(), name);
        const control = this.chosen();
        this.put(control ? withControl(plan, { ...control, group: name }) : plan);
      },
    );
  }

  // ---------------------------------------------------------------- the controls

  /** A control of a kind (CONTROL_KINDS) to the first place with room on the page shown. */
  protected add(kindIndex: number): void {
    const kind = CONTROL_KINDS[kindIndex];
    const page = this.page();
    if (!kind || !page) return;
    const spot = freeSpot(page, kind.width, kind.height);
    if (!spot) {
      this.message.set(
        `No room for a ${kind.name.toLowerCase()} (${kind.width} by ${kind.height} squares) on this page. Move or take away a control, or use another page.`,
      );
      return;
    }
    const plan = this.plan();
    const control = newControl(
      kind.kind,
      nextControlId(plan),
      { ...spot, width: kind.width, height: kind.height },
      this.store.stage(),
    );
    this.message.set('');
    this.put(withAdded(plan, this.pageIndex(), control));
    this.selected.set(control.id);
  }

  /** A change from the settings of the chosen control, into the control as the console has it now. */
  protected change(change: Partial<ConsoleControl>): void {
    const current = this.chosen();
    if (current) this.replace({ ...current, ...change });
  }

  /** A control as its settings changed it; one that grew where there is no room stays as it was. */
  protected replace(control: ConsoleControl): void {
    const page = this.page();
    if (!page) return;
    if (!fits(page, control, control.id)) {
      this.message.set(
        'There is no room for that where it stands: move it first, or make room beside it.',
      );
      return;
    }
    this.message.set('');
    this.put(withControl(this.plan(), control));
  }

  protected copy(control: ConsoleControl): void {
    const page = this.page();
    if (!page) return;
    const spot = freeSpot(page, control.width, control.height);
    if (!spot) {
      this.message.set('No room on this page for another one like it.');
      return;
    }
    const plan = this.plan();
    const twin = { ...control, ...spot, id: nextControlId(plan) };
    this.put(withAdded(plan, this.pageIndex(), twin));
    this.selected.set(twin.id);
  }

  protected remove(control: ConsoleControl): void {
    this.put(withoutControl(this.plan(), control.id));
    this.selected.set(null);
  }

  private put(plan: ConsolePlan): void {
    this.store.setConsole(plan);
  }

  // ---------------------------------------------------------------- dragging while laid out

  protected onControlDown(event: PointerEvent, control: ConsoleControl, resize = false): void {
    if (!this.editing() || event.button !== 0 || this.drag) return;
    event.preventDefault();
    event.stopPropagation();
    const square = this.squareAt(event.clientX, event.clientY);
    this.grid()?.nativeElement.setPointerCapture?.(event.pointerId);
    this.drag = {
      id: control.id,
      pointer: event.pointerId,
      x: event.clientX,
      y: event.clientY,
      within: { x: square.x - control.x, y: square.y - control.y },
      resize,
      moved: false,
    };
  }

  protected onGridDown(event: PointerEvent): void {
    // a press on the grid beside the controls: none is chosen, the panel shows the page
    if (this.editing() && event.target === event.currentTarget) this.selected.set(null);
  }

  protected onGridMove(event: PointerEvent): void {
    const drag = this.drag;
    if (!drag || event.pointerId !== drag.pointer) return;
    if (!drag.moved && Math.hypot(event.clientX - drag.x, event.clientY - drag.y) < DRAG_PX) return;
    drag.moved = true;
    const control = this.controls().find((item) => item.id === drag.id);
    const page = this.page();
    if (!control || !page) return;

    const square = this.squareAt(event.clientX, event.clientY);
    const place: Place = drag.resize
      ? {
          x: control.x,
          y: control.y,
          width: Math.min(COLUMNS - control.x + 1, Math.max(1, square.x - control.x + 1)),
          height: Math.min(ROWS - control.y + 1, Math.max(1, square.y - control.y + 1)),
        }
      : {
          x: Math.min(COLUMNS - control.width + 1, Math.max(1, square.x - drag.within.x)),
          y: Math.min(ROWS - control.height + 1, Math.max(1, square.y - drag.within.y)),
          width: control.width,
          height: control.height,
        };
    if (fits(page, place, control.id)) this.moving.set({ id: control.id, place });
  }

  protected onGridUp(event: PointerEvent): void {
    const drag = this.drag;
    if (!drag || event.pointerId !== drag.pointer) return;
    this.drag = null;
    const moving = this.moving();
    this.moving.set(null);
    const control = this.controls().find((item) => item.id === drag.id);
    if (!control) return;
    if (drag.moved && moving?.id === control.id) {
      const place = moving.place;
      if (
        place.x !== control.x ||
        place.y !== control.y ||
        place.width !== control.width ||
        place.height !== control.height
      )
        this.put(withControl(this.plan(), { ...control, ...place }));
    }
    if (!drag.moved || !drag.resize) this.selected.set(control.id);
  }

  /** The arrow keys move the chosen control a square; Enter chooses one. */
  protected onControlKey(event: KeyboardEvent, control: ConsoleControl): void {
    if (!this.editing()) return;
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.selected.set(control.id);
      return;
    }
    const step = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[
      event.key
    ];
    const page = this.page();
    if (!step || !page) return;
    event.preventDefault();
    const place = {
      x: control.x + step[0],
      y: control.y + step[1],
      width: control.width,
      height: control.height,
    };
    if (fits(page, place, control.id)) this.put(withControl(this.plan(), { ...control, ...place }));
  }

  // The square of the grid under a point of the window, from 1, kept on the page.
  private squareAt(clientX: number, clientY: number): { x: number; y: number } {
    const box = this.grid()?.nativeElement.getBoundingClientRect();
    if (!box || box.width <= 0 || box.height <= 0) return { x: 1, y: 1 };
    return {
      x: Math.min(
        COLUMNS,
        Math.max(1, Math.floor(((clientX - box.left) / box.width) * COLUMNS) + 1),
      ),
      y: Math.min(ROWS, Math.max(1, Math.floor(((clientY - box.top) / box.height) * ROWS) + 1)),
    };
  }

  // The window's height under the top of the grid's room, in the page's own pixels (the zoom of
  // Settings taken out): the grid is no higher, so that the page does not scroll.
  private measure(): void {
    const room = this.room()?.nativeElement;
    if (!room) return;
    const zoom =
      Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--zoom')) || 1;
    const top = room.getBoundingClientRect().top;
    this.roomHeight.set(Math.max(120, (window.innerHeight - top) / zoom - BOTTOM_PX));
  }
}
