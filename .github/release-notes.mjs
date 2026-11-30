// The notes of a release on GitHub: the messages of the commits since the release before (the
// newest tag "v..." that the commit before this one reaches), each with its title and its text,
// the lines of a paragraph joined again. Used by .github/workflows/release.yml:
//
//   node .github/release-notes.mjs v0.1.26 > notes.md
//
// The first release lists the commits since this workflow came, not the whole history. A commit whose
// text has the line "Release-Notes: none" (one that changes only a plan, say) is left out.

import { execFileSync } from 'node:child_process';

const tag = process.argv[2] ?? '';
const git = (...args) => execFileSync('git', args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
const tryGit = (...args) => {
  try {
    return git(...args).trim();
  } catch {
    return '';
  }
};

const previous = tryGit('describe', '--tags', '--abbrev=0', '--match', 'v*', 'HEAD^');
const range = previous ? [`${previous}..HEAD`] : sinceTheWorkflowCame();

// Title and text of each commit, the newest first: fields end with \x1f, commits with \x1e.
const commits = git('log', '--format=%s%x1f%b%x1e', ...range)
  .split('\x1e')
  .map((entry) => entry.trim())
  .filter((entry) => entry !== '')
  .map((entry) => entry.split('\x1f'))
  .filter(([, text = '']) => !/^Release-Notes:\s*none\s*$/im.test(text))
  .map(([title, text = '']) => ({
    title: plain(withoutCiMark(title.trim())),
    paragraphs: paragraphsOf(text).map(plain),
  }));

const lines = [];
for (const commit of commits) {
  lines.push(`## ${commit.title}`, '');
  for (const paragraph of commit.paragraphs) lines.push(paragraph, '');
}

lines.push(
  '---',
  '',
  '**Lumenet.exe** below is the whole desk in one file, for Windows 10 and 11 (64-bit), with nothing to install. ' +
    'Start it: the page opens in the browser, and Lumenet sits in the notification area of the taskbar, where its menu ' +
    'opens the page again, shows the log, and exits. Windows may say that it does not know the program (it is not ' +
    'signed): More info, then Run anyway.',
);

const server = process.env.GITHUB_SERVER_URL ?? 'https://github.com';
const repository = process.env.GITHUB_REPOSITORY;
if (previous && repository && tag) {
  lines.push('', `All changes since ${previous}: ${server}/${repository}/compare/${previous}...${tag}`);
}

process.stdout.write(`${lines.join('\n')}\n`);

// No release before: the commits from the one that added the release workflow on, whose runs may
// have made no release (a failed test). Only HEAD if that commit is not to be found.
function sinceTheWorkflowCame() {
  const added = tryGit('log', '--format=%H', '--diff-filter=A', '--', '.github/workflows/release.yml')
    .split('\n')
    .filter(Boolean)
    .pop();
  return added && tryGit('rev-parse', '--verify', `${added}^`) ? [`${added}^..HEAD`] : ['-1', 'HEAD'];
}

// "[skip ci]" in a title kept that push from making a release of its own; in the notes it says nothing.
function withoutCiMark(title) {
  return title.replace(/\s*\[(?:skip ci|ci skip|no ci|skip actions|actions skip)\]/gi, '').trim();
}

// A commit's text is plain text, the notes are Markdown: "0.1.<number of commits>" would be taken for
// an HTML tag and left out, so "<" is written as an entity.
function plain(text) {
  return text.replaceAll('<', '&lt;');
}

// The text of a commit as paragraphs: the lines of each joined again (they are wrapped in the
// commit), a list item on a line of its own, and the trailers such as Co-Authored-By left out.
function paragraphsOf(text) {
  const paragraphs = [];
  let current = '';
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (/^(Co-Authored-By|Signed-off-by):/i.test(line)) continue;
    if (line === '') {
      if (current) paragraphs.push(current);
      current = '';
    } else if (/^([-*]|\d+\.)\s/.test(line) && current) {
      paragraphs.push(current);
      current = line;
    } else {
      current = current ? `${current} ${line}` : line;
    }
  }
  if (current) paragraphs.push(current);
  return paragraphs;
}
