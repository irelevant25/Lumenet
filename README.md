# Lumenet

A lighting desk in the browser, in the old style with faders, and **dmxbox**: a small box that takes what the
desk sends over USB to the DMX512 cable of the lights.

![Lumenet at a glance: the Main view with the stack live, the Stack view, a page of the console and the stage plan with a wall of LED bars in fire](docs/screenshots/overview.png)

## What it does

* **Faders for 1 to 16 universes** of 512 channels, a page at a time, and **512 memories**: looks stored from the
  faders, each with a fader of its own (each device shows as many as you choose, 128 at first). Keys under the faders, independents at the side, a master, blackout,
  solo up and down, and a rate for everything that runs.
* **Several boxes at once**, each output playing a universe: by themselves, or as the project says. Besides
  the box, **Art-Net** nodes, **sACN** and DMX USB interfaces, the **Enttec DMX USB Pro** and the cheap
  **Open DMX USB** cables, play the universes as well.
* **A console for playing live:** pages of buttons, button matrices, sliders, knobs, a pad for moving heads
  and clocks, laid out on a grid by yourself. Looks one at a time in a group, colors for the groups at a touch,
  flashes while held, the tempo, a clock of the song; on a tablet too.
* **Sequences**, made by hand or from a template (chase, wave, strobe, fire, storm), and a **stack**: the cues
  of a show with their fades and waits, played one after the other with GO, at moments of the music, or at times of a timecode (MIDI or Art-Net);
  a cue sheet to print.
* **Effects** worked out live from a shape: circles and swings of moving heads, chases and pulses, rainbows
  and color chases, and patterns over the cells of LED bars by where they are on the stage. Each has a key and
  a fader, live speed, size and spread, and a preview; on Main and in the stack too.
* **Sounds:** music and other sounds from files, mixed by the desk program and played on a sound device of the
  PC, each with a key and a fader, its own level in decibels, fades, pan, speed, pitch, echo and reverb; a
  volume for all, MUTE and LISTEN on a second device; in the stack and in sequences, where a sound can play on
  through the steps after it until its end or a release. Beside them the tracks of the USB stick of a
  Soundcraft Ui mixer, played on the mixer's own player, its PLAYER channel the volume of all sounds and MUTE,
  both ways; the desk finds the mixer in the network by itself.
* **Sound to light:** music on a microphone or line in of the PC, or what the PC plays on one of its outputs
  (the desk's own sounds too), sets the tempo of the sequences and effects, and buttons of the console flash
  their lights on its beats; a control of the console hears it and shows what it hears.
* **Fixtures:** lights by their kind, taken from the Open Fixture Library (666 lights) or the library of QLC+
  (1,781), played by intensity and color, moving heads by pan and tilt too; groups with one fader for all their
  lights.
* **Stage:** a plan of the rig with every light in its live color, a strobe flashing too.
* **Projects** in files, with notes for the show, undo and redo, an autosave, and backups into a folder that
  Google Drive, OneDrive or Dropbox syncs.
* **A show that stops** (a crash, the PC switched off) starts again by itself, and continues where it stood:
  the stack at its cue, the faders, the effects and the sounds; the lights keep their look meanwhile.
* **Import and export:** Lumenet's own files: Export puts the project with its sounds, the stage, the settings,
  the shortcuts and the MIDI into one ZIP, and Import takes them back, here or on another device, also from a
  backup or a project file. Import also takes the shows of theatre consoles in USITT ASCII (`.asc`), as ETC Eos,
  Ion and Express, the ETC (AVAB) SmartFade and Strand consoles write them: their patch, cues, sequences,
  submasters and groups become the project. And it takes workspaces of QLC+ (`.qxw`): their fixtures with
  their kinds from QLC+'s library, scenes, chasers, EFX, RGB matrices, cue list and virtual console (see the
  [manual](MANUAL.md#what-is-on-the-page)).
* **Phones and tablets** in the same network can use the desk as well, with a password.
* **MIDI controllers** play the desk: their keys press its keys, their faders and knobs move its faders, and
  the desk lights their keys and moves their motorized faders. Learn maps a control in two presses; the Akai
  APC mini mk2, Korg nanoKONTROL2 and Behringer X-Touch Mini and Compact have ready-made mappings. Other
  programs such as QLab and TouchOSC work the same keys and faders with **OSC**.
* A keyboard shortcut for every key, the usual ones from the start, and settings for how each device shows
  the desk, with a setup by the kind of show on the first start.
* **Fourteen example shows** to start from, from a few looks and cues to a whole concert, three of effects (one
  of them all on a single LED bar of four cells), two of sounds, one whose cues come on the music, a concert
  played on the console and one played by the music.

The desk also works without the box, on other DMX hardware or none. The box speaks Art-Net too, so other
lighting software such as QLC+ can use it.

## At a glance

**The desk**

* **Runs on:** Windows, Linux, Raspberry Pi
* **Used from:** a web browser; phones, tablets and other computers in the same network too, with a password
* **Sends DMX through:** dmxbox, Art-Net, sACN, Enttec DMX USB Pro, Open DMX USB
* **Size:** up to 16 universes (8,192 channels), 512 memories, 512 effects and 512 sounds
* **Controllers:** MIDI (ready for Akai APC mini mk2, Korg nanoKONTROL2, Behringer X-Touch Mini and Compact),
  OSC (QLab, TouchOSC)
* **Timecode:** cues at times of MIDI timecode or Art-Net timecode
* **Sound:** music and sound files, also as cues; Soundcraft Ui mixers
* **After a crash:** starts again by itself, and the show continues where it stood
* **Opens shows from:** ETC, Strand and AVAB consoles (USITT ASCII), QLC+
* **Lights to choose from:** 666 in the Open Fixture Library, 1,781 in the QLC+ library

**dmxbox**

* **Works with:** Lumenet, and other lighting programs over Art-Net, such as QLC+
* **Computers:** Windows 11, macOS and Linux, with no driver to install (Windows 10: pick its built-in driver once)
* **DMX:** one universe (512 channels) per box; more boxes for more universes
* **Safety:** the DMX output is electrically isolated from the computer
* **RDM:** sets up the lights from the desk
* **Connections:** USB-C (box 0: micro-USB), DMX on 3-pin XLR, power over USB
* **Box 4 also has:** DMX IN, MIDI IN and OUT, USB OUT to the next box
* **Status:** the designs are ready; a first box 0, on a perfboard, is built and works

**System requirements**

* **Windows:** 10 or 11, 64-bit
* **Linux:** a 64-bit PC
* **Raspberry Pi:** 3, 4 or 5 with Raspberry Pi OS 64-bit (not tried on a real Pi yet)
* **Disk:** about 70 MB, plus your shows and sounds
* **Browser:** a current Chrome or Edge (others not tried yet)
* **Screen:** 1366 × 768 or larger on a computer; phones from 360 pixels wide
* **Phones and tablets:** in the same network as the computer
* **Sound:** any sound output of the computer
* **dmxbox:** a USB port, which also powers it

## Download

Every release on the [Releases](../../releases) page has the files; take those of the newest one:

| Computer | File |
|---|---|
| Windows 10 or 11, 64-bit | `Lumenet.exe`: the whole desk in one file |
| Raspberry Pi 3, 4 or 5 with Raspberry Pi OS 64-bit | `lumenet-linux-arm64.tar.gz` |
| A 64-bit Linux PC with systemd | `lumenet-linux-x64.tar.gz` |

* **The sources:** this repository, to run the desk from its code and change it (see
  [From the sources](#from-the-sources)).
* **A box:** what to order and what to buy and fit yourself is in each box's BOM.md, for example
  [box 4's](boxes/box4/BOM.md); the schematics, the boards and the firmware are in [DEV.md](DEV.md#1-hardware), and
  all five boxes in [boxes/](boxes/README.md).

## Installation

### Windows

Nothing to install: `Lumenet.exe` is the desk program, the page and the examples in one file.

1. Put `Lumenet.exe` in a folder of your own, such as Documents (not Program Files, where an update cannot
   put the new version in its place).
2. Start it. Windows may say that it does not know the program, as it is not signed: **More info**, then
   **Run anyway**.
3. The first time, the firewall asks whether Lumenet may be reached from the network: allow it, so that phones
   and tablets can use the desk (LAN).
4. The page opens in the browser (http://localhost:5080) and asks what kind of shows you run.
5. Plug in the dmxbox, or set up another output in Settings, Outputs.

Lumenet then sits in the notification area of the taskbar (Windows 11 may hide it under ^): a click on its icon
opens the page again, and its menu has Open Lumenet, Show the log and Exit. **Updates:** Settings, About says
when a newer version is out and puts it in place at a press. More in the [manual](MANUAL.md#lumenetexe).

### Raspberry Pi and Linux

The desk runs as a service from the start of the computer, and phones, tablets and PCs in the network use it in
their browser.

1. Get the file for the computer onto it: `lumenet-linux-arm64.tar.gz` for a Raspberry Pi,
   `lumenet-linux-x64.tar.gz` for a PC (in a browser on it, or copied there from another computer).
2. Unpack it and go into its folder:

   ```sh
   tar -xzf lumenet-linux-arm64.tar.gz    # on a PC: lumenet-linux-x64.tar.gz
   cd lumenet
   ```

3. Install it; the desk starts at once, and from then on with the computer:

   ```sh
   sudo ./install.sh
   ```

   With `sudo ./install.sh --screen` the desk also shows full screen on a screen of the computer.
4. At its end the script says the desk's address (`http://<address>:5080`) and the LAN password. Open the address
   in a browser on a phone, tablet or PC in the same network, and give the password.

**Updates:** unpack the newer release and run `sudo ./install.sh` in it again; the shows and the settings stay.
`sudo ./install.sh --remove` takes Lumenet away, and `journalctl -u lumenet` shows its log. More in the
[manual](MANUAL.md#lumenet-on-a-raspberry-pi-or-linux).

### From the sources

1. Install the .NET 10 SDK and Node.js 22.
2. Get this repository: clone it, or Download ZIP under Code.
3. Start `run.cmd` in its folder: it builds and starts the desk program and the page.
4. Open http://localhost:4200. Ctrl+C in its console stops both.

`sim.cmd` starts a simulated box, Art-Net node, sACN receiver or USB interface for the desk to play on, or a MIDI
controller to play it with, without the hardware (see [DEV.md](DEV.md#simulated-devices-simcmd)).

## A look at the desk

Every view of the top bar but Settings, each with the example that has the most of it.

### Main

![The Main view: example 6, A whole concert, on cue 5.0: the channel faders, the memories, the stack, the master, general and sound sections, and the independents](docs/screenshots/main.png)

The desk itself: the faders of the channels, a page at a time, and under them the memories, each with its key.
At the side the stack with its cues, the master, the rate, the volume of the sounds and the independents.

### Console

![The Console view: the page Busk of example 11, with colors for the groups, looks, effects, flashes, the tempo and clocks](docs/screenshots/console.png)

Pages of your own for playing live, laid out on a grid: buttons, button matrices for colors, sliders, knobs, a
pad for moving heads and clocks. Looks in a group are on one at a time; on a tablet too.

### Memories

![The Memories view: the levels of memory 1, Warm, of example 11 for every channel](docs/screenshots/memories.png)

What is stored: the keys along the top choose a memory, and the table under them shows the level it holds for
every channel of a universe, with each channel's name.

### Sequences

![The Sequences view: Party medium of example 11, five steps (a mood, a position and three effects), step 5 running](docs/screenshots/sequences.png)

A memory can hold a sequence instead of a look: steps of channels, memories, fixtures, groups, effects and
sounds, each with its up, wait and down times, played once, in a loop or at random while its fader is up.

### Stack

![The Stack view, live on cue 5.0 of example 6: the previous, the current and the next cue over the table of its 14 cues](docs/screenshots/stack.png)

The cues of a show, played with GO: the previous, current and next cue over the table of all of them, with what
each plays, its value, its times and the moment of a sound it may wait for.

### Stage

![The Stage view: example 13 with fire on its wall of LED bars, the side bars, the moving heads with their beams and the PARs in warm white](docs/screenshots/stage.png)

The plan of the rig, every light in the color it gives right now, with the beams of the moving heads. The stack
runs from here too, and a light chosen on the plan shows its faders at the side.

### Fixtures

![The Fixtures view: a fader for every light and group of example 13, and Spot 1 with its colors, where it points and its settings](docs/screenshots/fixtures.png)

A fader for every light of the plan and every group. A light chosen shows its colors, where a moving head points
and all its channels, with the wheels and settings of the fixture library.

### Effects

![The Effects view: example 13 with three effects running, and effect 2, Fire, with its three layers in the editor and its preview](docs/screenshots/effects.png)

Effects worked out live, each with a key and a fader: movements of the moving heads, chases, pulses, rainbows
and patterns over the cells of LED bars, in up to four layers. Speed, size and spread change while they run; the
preview shows them.

### Sounds

![The Sounds view: two sounds of example 9 playing, and sound 1 with its wave, its level and its settings](docs/screenshots/sounds.png)

Music and sound effects from files, played on a sound device of the PC, each with a key and a fader, its level
in decibels, fades, pan, speed, pitch, echo and reverb. They play in the stack too, as cues.

## What it runs on

**The desk** runs on Windows 10 and 11 (64-bit), and its page in a current browser. With LAN switched on in
the page, phones and tablets in the same network can use it too: they get the same page, laid out for their
screen, and get in with a password.

<img src="docs/screenshots/main-phone.png" alt="The Main view of Lumenet on a phone, used through LAN" width="260">

**The boxes:** five dmxboxes bring the desk to DMX. Each is a USB network adapter for the computer, which
Windows, macOS and Linux take without a driver, and the desk finds it by itself. One USB cable powers it and
carries the data.

| | <a href="boxes/box0/README.md"><img src="boxes/box0/3d/dmxbox0_print_front.png" alt="Box 0 in its printed case" width="120"></a><br>[**Box 0**](boxes/box0/README.md)<br>Pico, dev and demo | <a href="boxes/box1/README.md"><img src="boxes/box1/3d/dmxbox1_print_front.png" alt="Box 1 in its printed case" width="120"></a><br>[**Box 1**](boxes/box1/README.md)<br>PIC32 | <a href="boxes/box2/README.md"><img src="boxes/box2/3d/dmxbox2_print_front.png" alt="Box 2 in its printed case" width="120"></a><br>[**Box 2**](boxes/box2/README.md)<br>RP2040 | <a href="boxes/box3/README.md"><img src="boxes/box3/3d/dmxbox3_print_front.png" alt="Box 3 in its printed case" width="120"></a><br>[**Box 3**](boxes/box3/README.md)<br>RP2040 | <a href="boxes/box4/README.md"><img src="boxes/box4/3d/dmxbox4_print_front.png" alt="Box 4 in its printed case" width="120"></a><br>[**Box 4**](boxes/box4/README.md)<br>RP2040 |
|---|:---:|:---:|:---:|:---:|:---:|
| Isolated DMX output | ✅ | ✅ | ✅ | ✅ | ✅ |
| RDM: sets up the lights | ✅ | ✅ | ✅ | ✅ | ✅ |
| Number switch, for several boxes | ✅ | ✅ | ✅ | ✅ | ✅ |
| USB-C | ❌ | ✅ | ✅ | ✅ | ✅ |
| DMX IN: a console plays the desk | ❌ | ❌ | ❌ | ❌ | ✅ |
| MIDI IN and OUT | ❌ | ❌ | ❌ | ❌ | ✅ |
| USB OUT to the next box | ❌ | ❌ | ❌ | ✅ | ✅ |
| POWER socket for a charger | ❌ | ❌ | ❌ | ✅ | ✅ |
| Update firmware over USB | ✅ | ❌ | ✅ | ✅ | ✅ |
| Assembly | THT | THT | SMD | SMD | SMD |
| Soldered by external company | ❌ | ❌ | ✅ | ✅ | ✅ |
| Case | 3D printed | 3D printed | 3D printed | 3D printed | Aluminium or 3D printed |

Box 0 is for development and for presenting the desk; boxes 1 to 4 are for the stage. The pictures are renders of
the designs; none of the five has been built yet. The first box 0, a Raspberry Pi Pico on a perfboard, was built
and works with the desk.

## More

* [MANUAL.md](MANUAL.md): every view, key and setting of the desk.
* [DEV.md](DEV.md): the box's hardware and firmware, the PC side, how the desk is built and tested, the DX
  protocol, and what has been tried so far.
