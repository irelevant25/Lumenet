import { Component, computed, inject } from '@angular/core';
import { ChannelSection } from '../channel-section/channel-section';
import { DeskSettings } from '../../desk/desk-settings';
import { DeskStore } from '../../desk/desk-store';
import { EffectSection } from '../../effects/effect-section/effect-section';
import { Independents } from '../independents/independents';
import { GeneralSection } from '../general-section/general-section';
import { MasterSection } from '../master-section/master-section';
import { MemorySection } from '../memory-section/memory-section';
import { RecordSection } from '../../shared/record-section/record-section';
import { SoundMaster } from '../../sounds/sound-master/sound-master';
import { SoundSection } from '../../sounds/sound-section/sound-section';
import { StackSection } from '../../stack/stack-section/stack-section';

/**
 * The main view: at the left the faders, a section under another for each kind Settings shows rows
 * of (channels, memories, effects and sounds; none, 1, 2 or 4 rows of each), and at the right the
 * stack across the top of four columns: the master section over the record keys, the general
 * section, the sound section (MUTE and the volume), and at the right edge the independents (none
 * when Settings shows no keys).
 *
 * What Settings says about the main view goes onto its element as variables, so that it holds for
 * the main view only: --line (faders side by side, for a channel size chosen in Settings; the Memories
 * and Sequences views keep the window's), the rows of the sections, and the steps of the stack wheel.
 * A section gets its share of the height by its rows, and never less than its rows need at their
 * lowest (main-view.css): when the sections cannot all have that, the column of faders scrolls.
 */
@Component({
  host: {
    '[style.--line]': 'line()',
    '[style.--wheel-size]': 'wheelSize()',
    '[class.no-independents]': '!independents()',
  },
  imports: [
    ChannelSection,
    EffectSection,
    GeneralSection,
    Independents,
    MasterSection,
    MemorySection,
    RecordSection,
    SoundMaster,
    SoundSection,
    StackSection,
  ],
  selector: 'lm-main-view',
  styleUrl: './main-view.css',
  templateUrl: './main-view.html',
})
export class MainView {
  private readonly store = inject(DeskStore);
  private readonly settings = inject(DeskSettings);

  /** Faders side by side in a row, when Settings fixes the channel size; otherwise the window's. */
  protected readonly line = computed(() =>
    this.settings.channelSize() === 'auto' ? null : this.store.stripsPerRow(),
  );

  protected readonly wheelSize = this.settings.wheelSize;

  /** The rows of faders Settings shows of each kind: 0 for none, and then the section is left out. */
  protected readonly channelRows = this.settings.channelRows;
  protected readonly memoryRows = this.settings.memoryRows;
  protected readonly effectRows = this.settings.effectRows;
  protected readonly soundRows = this.settings.soundRows;

  /** True when Settings shows no row of faders of any kind: then Main says where they are chosen. */
  protected readonly noFaders = computed(
    () => this.channelRows() + this.memoryRows() + this.effectRows() + this.soundRows() === 0,
  );

  /**
   * The rows of the column of faders: one for each section shown, its share of the height as many
   * parts as it has rows of faders, at least as high as the section at its lowest (main-view.css).
   */
  protected readonly rows = computed(() => {
    const shares = [this.channelRows(), this.memoryRows(), this.effectRows(), this.soundRows()]
      .filter((rows) => rows > 0)
      .map((rows) => `minmax(auto, ${rows}fr)`);
    return shares.length > 0 ? shares.join(' ') : 'minmax(0, 1fr)';
  });

  /** True in a project of several universes: the U keys stand beside the title of the channels, as high as a key. */
  protected readonly universeKeys = computed(() => this.store.universes() > 1);

  /** False when Settings shows no independent key of any kind: then the section is left out. */
  protected readonly independents = computed(
    () =>
      this.settings.channelKeys() +
        this.settings.memoryKeys() +
        this.settings.effectKeys() +
        this.settings.soundKeys() >
      0,
  );
}
