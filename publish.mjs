// Makes Lumenet.exe: one file with the desk program, the page and the examples inside it, for
// Windows 10 and 11 on 64 bits, with nothing to install (.NET comes along). It sits in the
// notification area of the taskbar: its icon opens the page, its menu shows the log and exits.
// Used by publish.cmd, and by the release workflow on GitHub (.github/workflows/release.yml).
// With --linux it makes Lumenet for Linux instead: the desk program (backend\DmxBox.Server) for a
// 64-bit ARM computer (a Raspberry Pi) or a PC, with the page, the examples and install.sh beside it
// (linux\), in a tar.gz to unpack and install with sudo ./install.sh.
//
//   node publish.mjs                      publish\Lumenet.exe, version 0.1.<number of commits>
//   node publish.mjs --version 0.1.7      another version
//   node publish.mjs --print-version      only says which version it would give
//   node publish.mjs --linux arm64,x64    publish\lumenet-linux-arm64.tar.gz and lumenet-linux-x64.tar.gz
//   --page <folder>                       a page built before, in that folder, instead of building it
//
// It builds the page first (frontend\dist\lumenet\browser), then backend\Lumenet.

import { spawnSync } from 'node:child_process';
import {
  cpSync,
  existsSync,
  readdirSync,
  readFileSync,
  renameSync,
  rmSync,
  statSync,
  writeFileSync,
} from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const root = dirname(fileURLToPath(import.meta.url));
const frontendDir = join(root, 'frontend');
const angularCli = join(frontendDir, 'node_modules', '@angular', 'cli', 'bin', 'ng.js');
const project = join(root, 'backend', 'Lumenet', 'Lumenet.csproj');
const serverProject = join(root, 'backend', 'DmxBox.Server', 'DmxBox.Server.csproj');
const builtPage = join(frontendDir, 'dist', 'lumenet', 'browser');
const output = join(root, 'publish');
const exe = join(output, 'Lumenet.exe');

const args = process.argv.slice(2);
const version = versionToGive();
if (args.includes('--print-version')) {
  console.log(version);
  process.exit(0);
}

const say = (line) => console.log(`[publish] ${line}`);
say(`Lumenet ${version}`);

// ---- the page ----

// Built here, unless --page names a folder with one built before (Lumenet for Linux takes it from there).
const givenPage = valueOf('--page');
const pageFolder = givenPage ?? builtPage;
if (givenPage !== undefined && valueOf('--linux') === undefined) {
  say('--page is for --linux: Lumenet.exe takes the page that is built in frontend\\dist.');
  process.exit(1);
}
if (givenPage === undefined) {
  if (!existsSync(join(frontendDir, 'node_modules'))) {
    say('Installing the packages of the page (first time only)...');
    run('npm', ['install'], { cwd: frontendDir, shell: true });
  }

  say('Building the page...');
  run(process.execPath, [angularCli, 'build'], {
    cwd: frontendDir,
    env: { ...process.env, NG_CLI_ANALYTICS: 'false' },
  });
} else if (!existsSync(join(givenPage, 'index.html'))) {
  say(`There is no page (index.html) in ${givenPage}.`);
  process.exit(1);
}

// ---- Lumenet for Linux ----

const linux = valueOf('--linux');
if (linux !== undefined) {
  for (const arch of linux.split(',')) makeLinux(arch.trim());
  process.exit(0);
}

// ---- the exe ----

say('Making Lumenet.exe (the first time on a PC, this also fetches the .NET that goes into it)...');
rmSync(output, { recursive: true, force: true });
run(
  'dotnet',
  [
    'publish', project,
    '--configuration', 'Release',
    '--runtime', 'win-x64',
    '--self-contained', 'true',
    '--output', output,
    '-p:PublishSingleFile=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none',
    `-p:Version=${version}`,
    '-nologo',
  ],
  { cwd: root, env: { ...process.env, DOTNET_NOLOGO: '1', DOTNET_CLI_TELEMETRY_OPTOUT: '1' } },
);

// One file, or it is no single exe.
const others = readdirSync(output).filter((name) => name !== 'Lumenet.exe');
if (!existsSync(exe) || others.length > 0) {
  say(`Expected Lumenet.exe alone in ${output}, found: ${readdirSync(output).join(', ') || 'nothing'}`);
  process.exit(1);
}

const megabytes = (statSync(exe).size / 1024 / 1024).toFixed(1);
say(`Done: ${exe} (${megabytes} MB)`);

// ---- helpers ----

// Lumenet for Linux on one kind of processor (arm64: a Raspberry Pi 3, 4 or 5 with a 64-bit system; x64:
// a PC): the desk program as one file "lumenet" (.NET in it, no ICU needed), the page as wwwroot, the
// examples, install.sh and the systemd units with Unix line endings, and what it is for (arch, version).
// Packed by tarOf, so that lumenet and install.sh can be run also when it was made on Windows.
function makeLinux(arch) {
  if (!['arm64', 'x64'].includes(arch)) {
    say(`Linux is made for arm64 or x64, not "${arch}".`);
    process.exit(1);
  }

  const stage = join(output, `linux-${arch}`);
  const folder = join(stage, 'lumenet');
  const archive = join(output, `lumenet-linux-${arch}.tar.gz`);
  rmSync(stage, { recursive: true, force: true });
  rmSync(archive, { force: true });
  say(`Making Lumenet for Linux on ${arch} (the first time on a PC, this also fetches its .NET)...`);
  const repository = process.env.GITHUB_REPOSITORY;
  run(
    'dotnet',
    [
      'publish', serverProject,
      '--configuration', 'Release',
      '--runtime', `linux-${arch}`,
      '--self-contained', 'true',
      '--output', folder,
      '-p:PublishSingleFile=true',
      '-p:IncludeNativeLibrariesForSelfExtract=true',
      '-p:EnableCompressionInSingleFile=true',
      '-p:InvariantGlobalization=true',
      '-p:IsWebConfigTransformDisabled=true',
      '-p:DebugType=none',
      `-p:Version=${version}`,
      ...(repository ? [`-p:LumenetRepository=${repository}`] : []),
      '-nologo',
    ],
    { cwd: root, env: { ...process.env, DOTNET_NOLOGO: '1', DOTNET_CLI_TELEMETRY_OPTOUT: '1' } },
  );

  renameSync(join(folder, 'DmxBox.Server'), join(folder, 'lumenet'));
  for (const name of readdirSync(folder)) {
    // Debug files, the MIDI library's own files for Windows and macOS, the docs of the box library
    if (/\.(pdb|dll|dylib|xml)$/.test(name) || name === 'web.config' || name.startsWith('appsettings.Development')) {
      rmSync(join(folder, name));
    }
  }
  cpSync(pageFolder, join(folder, 'wwwroot'), { recursive: true });
  for (const name of readdirSync(join(root, 'linux'))) {
    const text = readFileSync(join(root, 'linux', name), 'utf8');
    writeFileSync(join(folder, name), text.replace(/\r\n/g, '\n'));
  }
  writeFileSync(join(folder, 'arch'), `${arch}\n`);
  writeFileSync(join(folder, 'version'), `${version}\n`);

  const runnable = new Set(['lumenet/lumenet', 'lumenet/install.sh']);
  const tar = tarOf(stage, 'lumenet', (path) => (runnable.has(path) ? 0o755 : 0o644));
  writeFileSync(archive, gzipSync(tar));
  const megabytes = (statSync(archive).size / 1024 / 1024).toFixed(1);
  say(`Done: ${archive} (${megabytes} MB)`);
}

// A tar archive (ustar, as GNU tar reads it) of a folder: its files with the modes modeOf gives, its
// folders 0755, owned by root (whoever unpacks it owns them).
function tarOf(base, top, modeOf) {
  const parts = [];
  const add = (path) => {
    const full = join(base, path);
    const stat = statSync(full);
    if (stat.isDirectory()) {
      parts.push(tarHeader(`${path}/`, 0, 0o755, '5', stat.mtime));
      for (const name of readdirSync(full).sort()) add(`${path}/${name}`);
      return;
    }
    const data = readFileSync(full);
    parts.push(tarHeader(path, data.length, modeOf(path), '0', stat.mtime), data);
    parts.push(Buffer.alloc((512 - (data.length % 512)) % 512));
  };
  add(top);
  parts.push(Buffer.alloc(1024));
  return Buffer.concat(parts);
}

// The 512 bytes before each file or folder: a name too long for its field is split into a prefix.
function tarHeader(path, size, mode, type, mtime) {
  let name = path;
  let prefix = '';
  if (Buffer.byteLength(name) > 100) {
    const cut = path.lastIndexOf('/', path.length - 2);
    prefix = path.slice(0, cut);
    name = path.slice(cut + 1);
    if (Buffer.byteLength(name) > 100 || Buffer.byteLength(prefix) > 155) {
      say(`A name is too long for the archive: ${path}`);
      process.exit(1);
    }
  }
  const octal = (value, digits) => `${value.toString(8).padStart(digits, '0')}\0`;
  const header = Buffer.alloc(512);
  header.write(name, 0, 100, 'utf8');
  header.write(octal(mode, 7), 100, 'latin1');
  header.write(octal(0, 7), 108, 'latin1');
  header.write(octal(0, 7), 116, 'latin1');
  header.write(octal(size, 11), 124, 'latin1');
  header.write(octal(Math.floor(mtime.getTime() / 1000), 11), 136, 'latin1');
  header.write('        ', 148, 'latin1');
  header.write(type, 156, 'latin1');
  header.write('ustar\0', 257, 'latin1');
  header.write('00', 263, 'latin1');
  header.write('root', 265, 'latin1');
  header.write('root', 297, 'latin1');
  header.write(prefix, 345, 155, 'utf8');
  let sum = 0;
  for (const byte of header) sum += byte;
  header.write(`${sum.toString(8).padStart(6, '0')}\0 `, 148, 'latin1');
  return header;
}

function run(command, commandArgs, options) {
  const result = spawnSync(command, commandArgs, { stdio: 'inherit', ...options });
  if (result.error) {
    say(`Could not start ${command}: ${result.error.message}`);
    process.exit(1);
  }
  if (result.status !== 0) process.exit(result.status ?? 1);
}

// The first two numbers from backend\Version.props, the number of commits as the third, so that
// a build of the same commit always gets the same number, here and on GitHub.
function versionToGive() {
  const given = valueOf('--version');
  if (given !== undefined) {
    if (!/^\d+\.\d+\.\d+$/.test(given)) {
      console.error(`A version is three numbers, like 0.1.7, not "${given}".`);
      process.exit(1);
    }
    return given;
  }

  const props = readFileSync(join(root, 'backend', 'Version.props'), 'utf8');
  const match = /<Version>(\d+)\.(\d+)\.\d+<\/Version>/.exec(props);
  if (!match) {
    console.error('backend\\Version.props has no <Version> of three numbers.');
    process.exit(1);
  }

  const count = spawnSync('git', ['rev-list', '--count', 'HEAD'], { cwd: root, encoding: 'utf8' });
  const commits = count.status === 0 ? count.stdout.trim() : '0';
  return `${match[1]}.${match[2]}.${commits}`;
}

function valueOf(name) {
  const at = args.indexOf(name);
  return at >= 0 ? args[at + 1] : undefined;
}
