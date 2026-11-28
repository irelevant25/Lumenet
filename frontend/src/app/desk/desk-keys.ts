import { DESK_ACTIONS, DeskAction, consoleActions } from './desk-actions';
import type { DeskStore } from './desk-store';
import { MEMORY_COUNT, UNIVERSE_SIZE } from './desk-types';
import { channelLabel } from './universes';

/*
 * The keys of the desk as the lists of Settings name them: one list for the Keyboard panel and the
 * MIDI panel alike, so that a key is in both or in neither, under the same name. MIDI adds what only
 * a controller has: the faders, and the keys of the pages shown (midi/midi-targets.ts).
 */

/**
 * The keys this project has: every key of the desk (desk-actions.ts) with the channel keys of its
 * universes only and a U key for each of several, then the keys of its console. The shortcuts and the
 * MIDI controls of the others are kept for a project that has them.
 */
export function projectKeys(store: DeskStore): DeskAction[] {
  const channels = store.channelCount();
  const universes = store.universes();
  const desk = DESK_ACTIONS.filter((action) => {
    const channel = /^channel\.(\d+)$/.exec(action.id);
    if (channel) return Number(channel[1]) <= channels;
    const universe = /^universe\.(\d+)$/.exec(action.id);
    return !universe || (universes > 1 && Number(universe[1]) <= universes);
  });
  return [...desk, ...consoleActions(store.consolePlan(), store.stage())];
}

/**
 * What the lists call a key: a channel key with its universe, "Channel key 113 (U2)"; a page key
 * with the channels or memories of its page (channels in the universe shown); any other as its label.
 */
export function keyLabel(action: DeskAction, store: DeskStore): string {
  const channel = /^channel\.(\d+)$/.exec(action.id);
  if (channel) return `Channel key ${channelLabel(Number(channel[1]))}`;
  const page = /^page\.(channel|memory)\.(\d+)$/.exec(action.id);
  if (!page) return action.label;

  const perPage = page[1] === 'channel' ? store.channelsPerPage() : store.memoriesPerPage();
  const count = page[1] === 'channel' ? UNIVERSE_SIZE : MEMORY_COUNT;
  const first = (Number(page[2]) - 1) * perPage + 1;
  const where = page[1] === 'channel' && store.universes() > 1 ? ' of the universe shown' : '';
  return first > count
    ? `${action.label} (not there with this channel size)`
    : `${action.label} (${first}-${first + perPage - 1}${where})`;
}
