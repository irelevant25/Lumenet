import type { QlcKindSent } from '../desk/hub-contract';
import {
  LibraryEntry,
  LibraryFixture,
  libraryFixture,
  libraryList,
} from '../fixtures/fixture-library';
import { qlcFixtureOf } from '../fixtures/qlc-library';

/**
 * A workspace of QLC+ (.qxw) for Import. The desk program makes the project of it (QlcImport.cs
 * there); the page first finds the kinds of its fixtures, which the workspace names only by maker,
 * model and mode: in QLC+'s fixture library, which the page reads for the Stage view anyway (see
 * qlc-library.ts), or in fixture files (.qxf) that the user adds, as QLC+ keeps the lights it does not
 * have in its library in a folder of the user's.
 */

/** A kind of fixture of a workspace: maker, model and mode as it names them, its channels, and how many of its fixtures are of it. */
export interface QlcFixtureKind {
  readonly manufacturer: string;
  readonly model: string;
  readonly mode: string;
  readonly channels: number;
  readonly fixtures: number;
}

/** What the workspace holds that the window tells before the import. */
export interface QlcWorkspaceView {
  /** All its fixtures, QLC+'s own packs of dimmers and RGB panels too. */
  readonly fixtures: number;
  /** The kinds of fixtures to look for: not QLC+'s own packs of dimmers and panels, which need no file. */
  readonly kinds: QlcFixtureKind[];
}

/** A fixture file (.qxf) the user added: its name and what it holds. */
export interface QlcFixtureFile {
  readonly name: string;
  readonly text: string;
}

/** What was found for the kinds of a workspace. */
export interface QlcKindsFound {
  readonly found: QlcKindSent[];
  readonly missing: QlcFixtureKind[];
  /** Why QLC+'s library could not be read, or a file added could not; empty when all went well. */
  readonly problems: string[];
}

/** The fixtures of a workspace, by kind. Throws an error with a message for the user when the text is no workspace of QLC+. */
export function qlcWorkspaceOf(xml: string, fileName: string): QlcWorkspaceView {
  const document = new DOMParser().parseFromString(xml, 'application/xml');
  const root = document.documentElement;
  if (document.getElementsByTagName('parsererror').length > 0 || root?.localName !== 'Workspace') {
    throw new Error(`"${fileName}" is no workspace of QLC+ that can be read.`);
  }

  const engine = childrenOf(root, 'Engine')[0];
  const fixtures = engine ? childrenOf(engine, 'Fixture') : [];
  const kinds = new Map<string, QlcFixtureKind>();
  for (const fixture of fixtures) {
    const manufacturer = textOf(fixture, 'Manufacturer');
    const model = textOf(fixture, 'Model');
    if (manufacturer === 'Generic' && (model === 'Generic' || model === 'RGBPanel')) continue;

    const mode = textOf(fixture, 'Mode');
    const channels = Math.max(1, Number.parseInt(textOf(fixture, 'Channels'), 10) || 1);
    const key = JSON.stringify([manufacturer, model, mode]);
    const known = kinds.get(key);
    kinds.set(key, { manufacturer, model, mode, channels, fixtures: (known?.fixtures ?? 0) + 1 });
  }
  return { fixtures: fixtures.length, kinds: [...kinds.values()] };
}

/**
 * The kinds of lights for the kinds of fixtures of a workspace: from the fixture files added first,
 * then from QLC+'s library. A kind is found when maker and model match (case, spaces and signs
 * aside), the mode has its name, and it has the workspace's number of channels.
 */
export async function findQlcKinds(
  kinds: readonly QlcFixtureKind[],
  files: readonly QlcFixtureFile[],
  fetcher: typeof fetch = fetch,
): Promise<QlcKindsFound> {
  const problems: string[] = [];
  const own: LibraryFixture[] = [];
  for (const file of files) {
    try {
      own.push(qlcFixtureOf(file.text, `qxf:${safeName(file.name)}`));
    } catch {
      problems.push(`"${file.name}" is no fixture file of QLC+ that can be read.`);
    }
  }

  const found: QlcKindSent[] = [];
  let missing: QlcFixtureKind[] = [];
  for (const kind of kinds) {
    const fixture = own.find(
      (each) => same(each.maker, kind.manufacturer) && same(each.model, kind.model),
    );
    const sent = fixture ? kindOf(kind, fixture) : null;
    if (sent) found.push(sent);
    else missing.push(kind);
  }
  if (missing.length === 0) return { found, missing, problems };

  let entries: LibraryEntry[];
  try {
    entries = await libraryList('qlcplus', fetcher);
  } catch (error) {
    problems.push(error instanceof Error ? error.message : String(error));
    return { found, missing, problems };
  }

  // Each file of the library once, for all modes of its model.
  const sources = new Map<QlcFixtureKind, LibraryEntry>();
  for (const kind of missing) {
    const entry = entries.find(
      (each) => same(each.maker, kind.manufacturer) && same(each.model, kind.model),
    );
    if (entry) sources.set(kind, entry);
  }
  const reads = new Map<string, Promise<LibraryFixture | null>>();
  for (const entry of sources.values()) {
    if (!reads.has(entry.source)) {
      reads.set(
        entry.source,
        libraryFixture(entry.source, entry.maker, fetcher).catch((error: unknown) => {
          problems.push(error instanceof Error ? error.message : String(error));
          return null;
        }),
      );
    }
  }

  const still: QlcFixtureKind[] = [];
  for (const kind of missing) {
    const entry = sources.get(kind);
    const fixture = entry ? await reads.get(entry.source)! : null;
    const sent = fixture ? kindOf(kind, fixture) : null;
    if (sent) found.push(sent);
    else still.push(kind);
  }
  missing = still;
  return { found, missing, problems: [...new Set(problems)] };
}

/** "Chauvet MiN Wash (13 Channel)": a kind as the window names it. */
export function qlcKindName(kind: QlcFixtureKind): string {
  const name = `${kind.manufacturer} ${kind.model}`.trim();
  return kind.mode ? `${name} (${kind.mode})` : name;
}

// The kind of light of a fixture's mode, if the light has that mode with the workspace's number of channels.
function kindOf(kind: QlcFixtureKind, fixture: LibraryFixture): QlcKindSent | null {
  const mode =
    fixture.modes.find((each) => each.name === kind.mode) ??
    fixture.modes.find((each) => same(each.name, kind.mode));
  if (!mode || mode.channels.length !== kind.channels) return null;
  return {
    manufacturer: kind.manufacturer,
    model: kind.model,
    mode: kind.mode,
    type: {
      id: 0,
      maker: fixture.maker,
      model: fixture.model,
      mode: mode.name,
      source: fixture.source,
      channels: mode.channels,
    },
  };
}

// Two names that are the same but for case, spaces and signs: "LED PAR56" and "Led Par 56".
function same(one: string, other: string): boolean {
  const plain = (text: string) => text.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, '');
  return plain(one) === plain(other);
}

// The name of a file as the desk program keeps a kind's source: letters, digits and a few signs.
function safeName(name: string): string {
  return name.replace(/[^A-Za-z0-9._()+&,-]+/g, '-').slice(0, 150) || 'fixture.qxf';
}

// The elements of this name right under an element, whatever namespace the file gives them.
function childrenOf(parent: Element, name: string): Element[] {
  return Array.from(parent.children).filter((child) => child.localName === name);
}

function textOf(parent: Element, name: string): string {
  return (childrenOf(parent, name)[0]?.textContent ?? '').trim();
}
