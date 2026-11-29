import { computed, signal } from '@angular/core';
import { actionLamp, ActionLamp } from '../action-lamps';
import { actionWithId } from '../desk-actions';
import type { DeskStore } from '../desk-store';
import { MAX_LEVEL, StageLight } from '../desk-types';
import { channelLamp, LampLevel, memoryLamp } from '../lamps';
import { effectLamp } from '../../effects/effects';
import { soundLamp } from '../../sounds/sounds';
import {
  mixedColor,
  mixesColor,
  panTiltOf,
  positionOf,
  rgbOfHex,
  typeOf,
  wheelShows,
} from '../../fixtures/fixtures';
import {
  ConsoleClock,
  ConsoleControl,
  ConsolePlan,
  ConsoleTarget,
  EMPTY_CONSOLE,
  KEY_TARGETS,
  consoleFaderName,
  parseConsoleFader,
  placeOfValue,
  sameColor,
  valueAtPlace,
} from '../../console/console';
import { DeskStoreProject } from './desk-store-project';
import { noteInOneLine } from '../notes';
import { channelLabel } from '../universes';

const FAINT: ActionLamp = { level: 1, blink: false };

/**
 * A clock of the console that was started: the moment in this page's time (performance.now()) at
 * which it stood at 0 while it runs, and how many seconds it had run when it was paused (null while
 * it runs).
 */
export interface ClockRun {
  readonly start: number;
  readonly paused: number | null;
}

/**
 * A layer of DeskStore: the console (the Console view). Its plan belongs to the project and goes to
 * the desk program whole, as the stage plan does. What its controls do happens here, through the
 * desk's own faders and keys, so that a console key and the desk's key are the same thing: memory 3
 * on the console and memory 3 on Main light up together, and the MIDI controllers and the keyboard
 * reach the console's keys as the page presses them.
 */
export abstract class DeskStoreConsole extends DeskStoreProject {
  /** The console of the project, as the desk program keeps it. */
  readonly consolePlan = signal<ConsolePlan>(EMPTY_CONSOLE);
  /** False while the desk program has not said (or is one from before the console). */
  readonly consoleKnown = signal(false);
  /** The clocks of the console that were started, by their numbers: see ClockRun. */
  readonly consoleClocks = signal<ReadonlyMap<number, ClockRun>>(new Map());
  /** The buttons of the beat that are lit, by their numbers: they flash on the beats of their Sound to light. */
  readonly consoleBeats = signal<ReadonlySet<number>>(new Set());
  /** The page of the console this device shows, from 0. It belongs to the device, not the project. */
  readonly consolePage = signal(0);
  /** The page shown, within the pages there are. */
  readonly shownConsolePage = computed(() =>
    Math.max(0, Math.min(this.consolePage(), this.consolePlan().pages.length - 1)),
  );

  // What a button held down (flash or solo) gives back when it is let go, by its number.
  private readonly consoleHeld = new Map<number, () => void>();
  // What a button of the beat flashed on a beat gives back when the flash is over, by its number.
  private readonly beatHeld = new Map<number, () => void>();

  /**
   * Takes the console as the owner laid it out: shown at once, and sent whole. The desk program
   * answers every page with the console as it keeps it; if it refuses, the page says why and fetches
   * the console it has.
   */
  setConsole(plan: ConsolePlan): void {
    this.consolePlan.set(plan);
    this.connection.invoke('SetConsole', plan).catch((error: Error) => {
      this.say(error.message);
      void this.fetchConsole();
    });
  }

  /** Shows a page of the console, from 0. */
  showConsolePage(index: number): void {
    this.consolePage.set(Math.max(0, index));
  }

  /**
   * A click on a clock: one at its start starts, one that runs pauses where it is, one that is paused
   * goes on from there. Shown at once, and on every page.
   */
  pressConsoleClock(id: number): void {
    const now = performance.now();
    this.consoleClocks.update((clocks) => {
      const run = clocks.get(id);
      const next: ClockRun = !run
        ? { start: now, paused: null }
        : run.paused !== null
          ? { start: now - run.paused * 1000, paused: null }
          : { start: run.start, paused: Math.max(0, now - run.start) / 1000 };
      return new Map(clocks).set(id, next);
    });
    this.run('PressConsoleClock', id);
  }

  /** A clock held down for a second: back at its start, where it stays. On every page. */
  resetConsoleClock(id: number): void {
    this.consoleClocks.update((clocks) => {
      const next = new Map(clocks);
      next.delete(id);
      return next;
    });
    this.run('ResetConsoleClock', id);
  }

  /**
   * The desk program flashes a lit button of the beat on a beat (true), and the flash is over (false):
   * what it drives is on for that moment, as a flash button holds it; a key of the desk is pressed. Only
   * the page that presses the keys hears of it.
   */
  beatConsole(id: number, down: boolean): void {
    const restore = this.beatHeld.get(id);
    this.beatHeld.delete(id);
    restore?.();
    if (!down) return;
    const found = this.consolePlan()
      .pages.flatMap((page) => page.controls)
      .find((control) => control.id === id);
    const target = found?.mode === 'beat' ? found.targets[0] : undefined;
    if (!target || target.kind === 'page') return;
    if (target.kind === 'key') {
      actionWithId(target.key)?.run?.({
        store: this as unknown as DeskStore,
        navigate: () => undefined,
      });
      return;
    }
    this.beatHeld.set(id, this.flashOn(target));
  }

  protected async fetchConsole(): Promise<void> {
    try {
      this.consolePlan.set((await this.connection.invoke('GetConsole')) ?? EMPTY_CONSOLE);
      this.consoleKnown.set(true);
    } catch {
      // A desk program from before the console. The Console view says so.
      this.consolePlan.set(EMPTY_CONSOLE);
      this.consoleKnown.set(false);
    }
  }

  protected async fetchConsoleClocks(): Promise<void> {
    try {
      this.takeConsoleClocks((await this.connection.invoke('GetConsoleClocks')) ?? []);
    } catch {
      // A desk program from before the console: no clocks.
    }
  }

  /** The clocks that were started, as the desk program says them: how long each has run, and paused or not. */
  protected takeConsoleClocks(clocks: readonly ConsoleClock[]): void {
    const now = performance.now();
    this.consoleClocks.set(
      new Map(
        clocks.map((clock) => [
          clock.id,
          { start: now - clock.seconds * 1000, paused: clock.paused ? clock.seconds : null },
        ]),
      ),
    );
  }

  protected async fetchConsoleBeats(): Promise<void> {
    try {
      this.takeConsoleBeats((await this.connection.invoke('GetConsoleBeats')) ?? []);
    } catch {
      // A desk program from before the buttons of the beat: none lit.
    }
  }

  /** The buttons of the beat that are lit, as the desk program says them. */
  protected takeConsoleBeats(lit: readonly number[]): void {
    this.consoleBeats.set(new Set(lit));
  }

  /**
   * What a control drives, as its key says it when it has no label: the note of a memory or a
   * channel, the name of a group, a light, an effect, a sound or a page, the word of a key of the desk.
   */
  consoleTargetName(target: ConsoleTarget | undefined): string {
    if (!target) return '';
    const number = target.number;
    const effect = () => this.effectsByNumber().get(number)?.name || `Effect ${number}`;
    switch (target.kind) {
      case 'memory':
        return noteInOneLine(this.memoryNotes()[number - 1] ?? '') || `Memory ${number}`;
      case 'channel':
        return (
          noteInOneLine(this.channelNotes()[number - 1] ?? '') || `Channel ${channelLabel(number)}`
        );
      case 'group':
        return this.stage().groups.find((group) => group.id === number)?.name || 'Group';
      case 'fixture':
        return this.stage().lights.find((light) => light.id === number)?.name || 'Light';
      case 'effect':
        return effect();
      case 'effect-speed':
        return `Speed: ${effect()}`;
      case 'effect-size':
        return `Size: ${effect()}`;
      case 'effect-spread':
        return `Spread: ${effect()}`;
      case 'sequence':
        return `Speed: ${noteInOneLine(this.memoryNotes()[number - 1] ?? '') || `memory ${number}`}`;
      case 'sound':
        return this.soundsByNumber().get(number)?.name || `Sound ${number}`;
      case 'key':
        return KEY_TARGETS.find((key) => key.key === target.key)?.word ?? target.key;
      case 'page':
        return this.consolePlan().pages[number - 1]?.name || `Page ${number}`;
      case 'master':
        return 'Master';
      case 'rate':
        return 'Rate';
      case 'sound-volume':
        return 'Volume';
      default:
        return '';
    }
  }

  // ---------------------------------------------------------------- buttons

  /** How a button of the console is lit: as the key of what it drives is on the desk. */
  consoleLamp(control: ConsoleControl): ActionLamp {
    // A button of the beat is lit while it flashes on the beats, whatever it drives.
    if (control.mode === 'beat')
      return { level: this.consoleBeats().has(control.id) ? 3 : 1, blink: false };
    const target = control.targets[0];
    if (!target) return FAINT;
    if (target.kind === 'key') return actionLamp(target.key, this as unknown as DeskStore, '');
    if (target.kind === 'page')
      return { level: this.shownConsolePage() === target.number - 1 ? 3 : 1, blink: false };
    return { level: this.targetLamp(target), blink: false };
  }

  /**
   * A button of the console goes down (true) or up again. A toggle switches what it drives on or off
   * on its way down: on, it switches the other buttons of its group off first, and starts the clocks
   * that the group starts. A flash holds what it drives on while it is down, a solo also lets every
   * other light go dark (as SOLO UP; for a memory or a channel, else it flashes); let go, all is as
   * before. A key of the desk is pressed, a page of the console shown.
   */
  pressConsole(control: ConsoleControl, down: boolean): void {
    const target = control.targets[0];
    if (!target) return;
    if (control.mode === 'beat') {
      if (down) this.switchBeat(control, !this.consoleBeats().has(control.id));
      return;
    }
    if (target.kind === 'key') {
      if (down)
        actionWithId(target.key)?.run?.({
          store: this as unknown as DeskStore,
          navigate: () => undefined,
        });
      return;
    }
    if (target.kind === 'page') {
      if (down) this.showConsolePage(target.number - 1);
      return;
    }

    if (control.mode === 'toggle') {
      if (!down) return;
      const on = !this.targetOn(target);
      if (on) this.releaseGroup(control);
      this.switchTarget(target, on);
      if (on) this.startGroupClocks(control.group);
      return;
    }

    if (down) {
      if (this.consoleHeld.has(control.id)) return;
      const solo =
        control.mode === 'solo' && (target.kind === 'memory' || target.kind === 'channel');
      this.consoleHeld.set(control.id, solo ? this.soloOn(target) : this.flashOn(target));
      this.startGroupClocks(control.group);
      return;
    }
    const restore = this.consoleHeld.get(control.id);
    this.consoleHeld.delete(control.id);
    restore?.();
  }

  /** True while a button of the console holds what it drives (a flash or a solo held down). */
  consoleHolds(id: number): boolean {
    return this.consoleHeld.has(id);
  }

  // A key of the group switched on: every clock the group starts begins again, on every page.
  private startGroupClocks(group: string): void {
    if (!group) return;
    const now = performance.now();
    const clocks = this.consolePlan()
      .pages.flatMap((page) => page.controls)
      .filter(
        (control) => control.kind === 'clock' && control.show !== 'time' && control.group === group,
      );
    if (clocks.length === 0) return;
    this.consoleClocks.update((runs) => {
      const next = new Map(runs);
      for (const clock of clocks) next.set(clock.id, { start: now, paused: null });
      return next;
    });
    this.run('StartConsoleClocks', group);
  }

  // A button of the beat lit or put out, on every page. Lit, it is the one of its group that is on.
  private switchBeat(control: ConsoleControl, on: boolean): void {
    if (on) this.releaseGroup(control);
    this.consoleBeats.update((lit) => {
      const next = new Set(lit);
      if (on) next.add(control.id);
      else next.delete(control.id);
      return next;
    });
    this.run('SetConsoleBeat', control.id, on);
    if (on) this.startGroupClocks(control.group);
  }

  // Every other button of the group that is on goes off, wherever it is in the console: what it
  // drives, or the flashes on the beat of a button of the beat.
  private releaseGroup(control: ConsoleControl): void {
    if (!control.group) return;
    for (const page of this.consolePlan().pages) {
      for (const other of page.controls) {
        if (other.id === control.id || other.kind !== 'button' || other.group !== control.group)
          continue;
        if (other.mode === 'beat') {
          if (this.consoleBeats().has(other.id)) this.switchBeat(other, false);
          continue;
        }
        const target = other.targets[0];
        if (target && this.targetOn(target)) this.switchTarget(target, false);
      }
    }
  }

  // The lamp of what a button drives, faint, half or full.
  private targetLamp(target: ConsoleTarget): LampLevel {
    const number = target.number;
    switch (target.kind) {
      case 'memory':
        return memoryLamp(
          this.memoryLevels()[number - 1] ?? 0,
          this.memoryStored()[number - 1] ?? false,
        );
      case 'channel':
        return channelLamp(this.channels()[number - 1] ?? 0);
      case 'group':
      case 'fixture': {
        const lights = this.consoleLights(target);
        if (lights.length === 0) return 1;
        const intensity = Math.max(...lights.map((light) => this.fixtureIntensity(light)));
        return intensity >= MAX_LEVEL ? 3 : intensity > 0 ? 2 : 1;
      }
      case 'effect':
        return effectLamp(this.effectsByNumber().get(number), this.effectPlaybacks().get(number));
      case 'sound':
        return soundLamp(this.soundsByNumber().get(number), this.soundPlaybacks().get(number));
      default:
        return 1;
    }
  }

  // True while what a button drives is on: a fader up, an effect running, a sound playing.
  private targetOn(target: ConsoleTarget): boolean {
    const number = target.number;
    switch (target.kind) {
      case 'memory':
        return (this.memoryLevels()[number - 1] ?? 0) > 0;
      case 'channel':
        return (this.channels()[number - 1] ?? 0) > 0;
      case 'group':
      case 'fixture':
        return this.consoleLights(target).some((light) => this.fixtureIntensity(light) > 0);
      case 'effect':
        return this.effectPlaybacks().get(number)?.running === true;
      case 'sound':
        return this.soundPlaybacks().get(number)?.playing === true;
      default:
        return false;
    }
  }

  // Switches what a button drives on or off, as its key on the desk would.
  private switchTarget(target: ConsoleTarget, on: boolean): void {
    const number = target.number;
    switch (target.kind) {
      case 'memory':
        this.setMemoryLevel(number, on ? MAX_LEVEL : 0);
        break;
      case 'channel':
        this.setChannel(number, on ? target.value : 0);
        break;
      case 'group':
      case 'fixture':
        for (const light of this.consoleLights(target))
          this.setFixtureIntensity(light, on ? MAX_LEVEL : 0);
        break;
      case 'effect':
        if (this.targetOn(target) !== on && this.effectsByNumber().has(number))
          this.effectControl(number, 'toggle');
        break;
      case 'sound':
        if (this.targetOn(target) !== on) this.toggleSound(number);
        break;
    }
  }

  // A flash: what the button drives is on at once, and goes back as it was when the button is let go.
  private flashOn(target: ConsoleTarget): () => void {
    const number = target.number;
    switch (target.kind) {
      case 'memory': {
        const before = this.memoryLevels()[number - 1] ?? 0;
        this.setMemoryLevel(number, MAX_LEVEL);
        return () => this.setMemoryLevel(number, before);
      }
      case 'channel': {
        const before = this.channels()[number - 1] ?? 0;
        this.setChannel(number, target.value);
        return () => this.setChannel(number, before);
      }
      case 'group':
      case 'fixture': {
        const lights = this.consoleLights(target);
        const before = lights.map((light) => this.fixtureIntensity(light));
        for (const light of lights) this.setFixtureIntensity(light, MAX_LEVEL);
        return () =>
          lights.forEach((light, index) => this.setFixtureIntensity(light, before[index]));
      }
      case 'effect': {
        if (!this.effectsByNumber().has(number)) return () => undefined;
        const before = this.effectPlaybacks().get(number);
        const level = before?.running ? before.level : 0;
        this.effectControl(number, 'level', 100);
        return () => this.effectControl(number, 'level', level);
      }
      case 'sound': {
        if (!this.soundsByNumber().has(number)) return () => undefined;
        const before = this.soundPlaybacks().get(number);
        const level = before?.playing ? before.level : 0;
        this.soundControl(number, 'level', 100);
        return () => this.soundControl(number, 'level', level);
      }
      default:
        return () => undefined;
    }
  }

  // A solo of a memory or a channel: its fader at full and every other light dark, as SOLO UP does.
  private soloOn(target: ConsoleTarget): () => void {
    const kind = target.kind === 'memory' ? 'memory' : 'channel';
    const number = target.number;
    // A solo is for the light: an attribute (a pan, a tilt) does not move with it.
    if (kind === 'channel' && this.roles().attribute[number - 1]) return () => undefined;
    const before =
      kind === 'memory'
        ? (this.memoryLevels()[number - 1] ?? 0)
        : (this.channels()[number - 1] ?? 0);
    this.setLevel(kind, number, MAX_LEVEL);
    this.holdSolo(true, kind, number, true);
    return () => {
      this.setLevel(kind, number, before);
      this.holdSolo(true, kind, number, false);
    };
  }

  /** The lights a control plays: those of a group, or the one light, as the stage plan has them now. */
  consoleLights(target: ConsoleTarget): StageLight[] {
    if (target.kind === 'fixture')
      return this.stage().lights.filter((light) => light.id === target.number);
    const group = this.stage().groups.find((item) => item.id === target.number);
    return group ? this.groupLights(group) : [];
  }

  // ---------------------------------------------------------------- matrix

  /**
   * How a key of a matrix is lit: full when every light of its row shines in its color, half when
   * some do. A light with a color wheel shines in it while its wheel stands in the slot nearest it.
   */
  consoleCellLamp(control: ConsoleControl, row: number, column: number): LampLevel {
    const target = control.targets[row];
    const swatch = control.colors[column];
    if (!target || !swatch) return 1;
    const shown = this.shownChannels();
    const plan = this.stage();
    const wanted = rgbOfHex(swatch.color);
    const lights = this.consoleLights(target).filter((light) => this.fixtureIntensity(light) > 0);
    if (lights.length === 0) return 1;
    const colored = lights.filter((light) =>
      mixesColor(light)
        ? sameColor(mixedColor(light, shown), swatch.color)
        : wheelShows(light, typeOf(plan, light), shown, wanted),
    ).length;
    return colored === lights.length ? 3 : colored > 0 ? 2 : 1;
  }

  /**
   * A key of a matrix: the lights of its row take its color (a color wheel its nearest slot), a dark
   * light coming up to full with it. Pressed while it is lit, it takes them down again.
   */
  pressConsoleCell(control: ConsoleControl, row: number, column: number): void {
    const target = control.targets[row];
    const swatch = control.colors[column];
    if (!target || !swatch) return;
    if (this.consoleCellLamp(control, row, column) === 3) {
      for (const light of this.consoleLights(target)) this.setFixtureIntensity(light, 0);
      return;
    }
    const color = rgbOfHex(swatch.color);
    for (const light of this.consoleLights(target)) this.setFixtureColor(light, color);
    this.startGroupClocks(control.group);
  }

  // ---------------------------------------------------------------- sliders, knobs and pads

  /** Where a slider or a knob stands for what it moves, 0 to 255, as that fader stands on the desk. */
  consoleFaderPlace(target: ConsoleTarget): number {
    return placeOfValue(target.kind, this.consoleFaderValue(target));
  }

  /** What a slider or a knob moves, as the desk has it: a level, BPM, a speed, per cent or decibels. */
  consoleFaderValue(target: ConsoleTarget): number {
    const number = target.number;
    switch (target.kind) {
      case 'memory':
        return this.memoryLevels()[number - 1] ?? 0;
      case 'channel':
        return this.channels()[number - 1] ?? 0;
      case 'group':
      case 'fixture':
        return Math.max(
          0,
          ...this.consoleLights(target).map((light) => this.fixtureIntensity(light)),
        );
      case 'master':
        return this.master();
      case 'rate':
        return this.bpm();
      case 'sequence':
        return this.sequences()[number]?.speed ?? 1;
      case 'effect':
        return this.effectPlaybacks().get(number)?.level ?? 0;
      case 'effect-speed':
        return this.effectPlaybacks().get(number)?.speed ?? 120;
      case 'effect-size':
        return this.effectPlaybacks().get(number)?.size ?? 100;
      case 'effect-spread':
        return this.effectPlaybacks().get(number)?.spread ?? 100;
      case 'sound':
        return this.soundPlaybacks().get(number)?.level ?? 0;
      case 'sound-volume':
        return this.soundDecibels();
      default:
        return 0;
    }
  }

  /** A slider or a knob moved to a place, 0 to 255: what it moves goes there, as that fader on the desk would. */
  moveConsoleFader(target: ConsoleTarget, place: number): void {
    const number = target.number;
    const value = valueAtPlace(target.kind, place);
    switch (target.kind) {
      case 'memory':
        this.setMemoryLevel(number, value);
        break;
      case 'channel':
        if (number <= this.channelCount()) this.setChannel(number, value);
        break;
      case 'group':
      case 'fixture':
        for (const light of this.consoleLights(target)) this.setFixtureIntensity(light, value);
        break;
      case 'master':
        this.setMaster(value);
        break;
      case 'rate':
        this.setBpm(value);
        break;
      case 'sequence':
        if (this.sequences()[number]) this.setSequenceSpeed(number, value);
        break;
      case 'effect':
        if (this.effectsByNumber().has(number)) this.effectControl(number, 'level', value);
        break;
      case 'effect-speed':
        if (this.effectsByNumber().has(number)) this.effectControl(number, 'speed', value);
        break;
      case 'effect-size':
        if (this.effectsByNumber().has(number)) this.effectControl(number, 'size', value);
        break;
      case 'effect-spread':
        if (this.effectsByNumber().has(number)) this.effectControl(number, 'spread', value);
        break;
      case 'sound':
        if (this.soundsByNumber().has(number)) this.soundControl(number, 'level', value);
        break;
      case 'sound-volume':
        this.setSoundVolume(value);
        break;
    }
  }

  /** Where the moving heads of a pad point (pan across, tilt down, each 0 to 1): the first that can; null for none. */
  consolePad(target: ConsoleTarget): { x: number; y: number } | null {
    const plan = this.stage();
    const shown = this.shownChannels();
    for (const light of this.consoleLights(target)) {
      const axes = panTiltOf(light, typeOf(plan, light));
      if (axes) return positionOf(axes, shown);
    }
    return null;
  }

  /** Points every moving head of a pad there. */
  moveConsolePad(target: ConsoleTarget, x: number, y: number): void {
    for (const light of this.consoleLights(target)) this.setFixturePosition(light, x, y);
  }

  // ---------------------------------------------------------------- faders by name (MIDI, OSC)

  /**
   * A fader of the console moved by its name ("fader.console.12.3", see consoleFaderName) to a place,
   * 0 to 255, as a MIDI controller or OSC moves it: fader 3 of slider 12, knob 12 (1), or the pan (1)
   * or tilt (2) of pad 12. A name of nothing the console has does nothing.
   */
  moveConsoleFaderNamed(name: string, place: number): void {
    const fader = parseConsoleFader(name);
    if (!fader) return;
    const control = this.consolePlan()
      .pages.flatMap((page) => page.controls)
      .find((item) => item.id === fader.id);
    if (!control) return;
    const target = control.kind === 'pad' ? control.targets[0] : control.targets[fader.part - 1];
    if (!target) return;
    if (control.kind === 'pad') {
      const at = this.consolePad(target) ?? { x: 0.5, y: 0.5 };
      const share = Math.min(MAX_LEVEL, Math.max(0, place)) / MAX_LEVEL;
      if (fader.part === 1) this.moveConsolePad(target, share, at.y);
      else if (fader.part === 2) this.moveConsolePad(target, at.x, share);
      return;
    }
    if (control.kind === 'slider' || control.kind === 'knob') this.moveConsoleFader(target, place);
  }

  /**
   * Where the faders of the console stand that only the page moves (one of a group of lights or a
   * light, the pan and tilt of a pad), 0 to 255, by their names: the desk program needs them for the
   * pickup and the motors of MIDI controllers. The others are faders of the desk, which it knows.
   */
  readonly consolePageFaders = computed<ReadonlyMap<string, number>>(() => {
    const positions = new Map<string, number>();
    for (const control of this.consolePlan().pages.flatMap((page) => page.controls)) {
      if (control.kind === 'pad') {
        const target = control.targets[0];
        const at = target ? this.consolePad(target) : null;
        positions.set(consoleFaderName(control.id, 1), Math.round((at?.x ?? 0) * MAX_LEVEL));
        positions.set(consoleFaderName(control.id, 2), Math.round((at?.y ?? 0) * MAX_LEVEL));
        continue;
      }
      if (control.kind !== 'slider' && control.kind !== 'knob') continue;
      control.targets.forEach((target, index) => {
        if (target.kind === 'group' || target.kind === 'fixture')
          positions.set(consoleFaderName(control.id, index + 1), this.consoleFaderPlace(target));
      });
    }
    return positions;
  });
}
