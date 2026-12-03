# Building and changing Lumenet

For people who build the dmxbox or change the code: the box's hardware and firmware, the PC side, how the
desk is built and tested, the DX protocol, Art-Net, sACN and the DMX USB Pro, and what has been tried so far. The [README](README.md) says what
Lumenet is and how to get it; the [manual](MANUAL.md) describes the desk.

## The dmxbox in short

There are five boxes ([boxes/](boxes/README.md)); this file describes the full one, **dmxbox 4** (box 4,
called dmxbox 3 until 2026-11-28). It is a small box with three **USB-C sockets** on one side (IN to the
computer, OUT to the next box, POWER for a charger when the computer's port gives too little) and, in its wall,
a **3-pin XLR DMX output**, a **DMX input** and **MIDI IN and OUT**. One USB cable powers it and carries the data; boxes hang one
behind the other, so several need only one USB port of the computer. Box 3 is box 4 without DMX IN and MIDI.
Boxes 0 to 2 are simpler: one USB socket, DMX with RDM and the box-number switch, no MIDI, no DMX IN and no chain.

When you plug it in, the computer sees a new network adapter with exactly one device behind it: the box, at
**10.1.n.1**, where n is the number set on its switch (0 to 255). It sees a MIDI interface "dmxbox 4" too. So the
box is controlled over UDP like a network device, but there is no network to set up:

* **Art-Net** (UDP 6454) is supported, RDM included, so QLC+ and other lighting software work with it.
* The **DX protocol** (UDP 7000) is a custom, reliable command protocol. It uses sequence numbers, ACKs,
  retransmits and duplicate detection. Fades run on the box, so they stay smooth even if the PC hiccups.
* **RDM:** the box finds the lights with RDM on its DMX line by itself and passes the desk's requests to them:
  their address, mode and name, and Identify (the RDM tab of Settings).
* **DMX IN:** a console on the box's DMX input plays the desk as a MIDI controller does: the desk asks the
  box what came in and maps its channels to keys and faders (see [MIDI controllers](#midi-controllers)).

```
 PC ──USB──► hub ──► RP2040 core 0: USB network adapter and MIDI, protocols, RDM, flash
              │      RP2040 core 1: fade engine ──► PIO + DMA ──► 6N137 ──► THVD2410 ──► XLR-3
              └──► OUT: the next box                  RDM answers ◄── 6N137 ◄──┘
 a console ──► XLR-3 DMX IN ──► THVD2410 ──► 6N137 ──► PIO 1 ──► core 0 ──► the desk asks (GET_INPUT)
```

Boxes 0 and 1 are made for soldering by hand: box 0 is a Raspberry Pi Pico, for development and for presenting
the desk, box 1 a PIC32 with its own firmware (`firmware/pic32`). The first box 0, on a perfboard, is still played
by the desk at 192.168.7.1; see [boxes/](boxes/README.md). Until 2026-11-29 boxes 0 to 2 were called boxes 1 to 3.

## What is where

| Folder / file | Contents |
|---|---|
| `firmware/rp2040/` | The firmware of the RP2040 boxes (0, 2, 3 and 4), one Pico SDK project (C): `build.cmd N` builds it for box N with the settings in `boxes/boxN/firmware`, `flash.cmd` puts it onto a box. `src/` is the RP2040's own code (main program, DMX and RDM line, board, MIDI, flash). |
| `firmware/pic32/` | The firmware of dmxbox 1 (C, MPLAB XC32): `build.cmd` builds it with the settings in `boxes/box1/firmware`, `flash.cmd` writes it into the PIC with a programmer. `src/` is the PIC32's own code (main program, DMX and RDM line, board, flash). |
| `firmware/common/` | The C code without SDK calls, which both firmwares, the simulator and the tests run: the network stack, the address server, Art-Net, the DX protocol, RDM, the MIDI bytes, the fade engine, the presets, the USB tables and the frames of DMX IN; and `config.h`, the settings all boxes share. |
| `firmware/sim/` | The **same** C code as the firmware, running on a PC over normal sockets, with lights that answer RDM in its memory: dmxbox 4, and a box with two outputs for the tests. Use it to develop software before the hardware exists. |
| `firmware/test/` | The firmware's tests on a PC: the network code and the whole main program on pretend hardware, RDM and MIDI, and box 1's DMX line. |
| `firmware/archive/` | The first firmware of the box with the Pico (`pico/`, box 0 on its perfboard) and of the PIC32 box, box 1 (`pic32/`, its perfboard design, then called dmxbox 2). |
| `backend/` | .NET: the `DmxBox` library, the `dmxbox` command-line tool, the server of the Lumenet desk, `Lumenet.exe` (`backend/Lumenet`), the simulated devices of `sim.cmd` (`backend/DmxBox.Sim`), and the tests. |
| `backend/DmxBox.Server/` | The desk program, a folder for each part, each folder a namespace of its own: `Core/` (the desk itself: `Desk.cs` and its parts `Desk.Stack.cs`, `Desk.Sounds.cs` ..., its clock and its undo), `Api/` (the hub the page talks to, and its answers), `Stack/`, `Sequences/`, `Effects/`, `Stage/` (the stage plan and the fixtures on it), `VirtualConsole/` (the console of the Console view: its pages and controls), `Sounds/` (with the Soundcraft Ui mixer), `Midi/`, `Boxes/` (the dmxboxes), `Rdm/` (the lights with RDM through the boxes), `Outputs/` (Art-Net, sACN and the DMX USB interfaces), `Lan/` (who may use the desk), `Projects/` (the project files and the autosave) and `Import/` (show files of theatre consoles and workspaces of QLC+). `Program.cs` starts it, and `GlobalUsings.cs` makes the namespace of every folder known in every file. |
| `backend/DmxBox.Tests/` | The tests, in the folders of what they test; `Support/` holds what many tests share (the test server, the client of the hub, a clock set by hand), and `Client/` the tests of the `DmxBox` library against the simulated box. |
| `frontend/` | Angular: the page of the Lumenet fader desk. `src/app` has a folder for each view and each part of the desk, see [its README](frontend/README.md#where-things-are). |
| `run.cmd` | Starts the Lumenet desk: backend and frontend together. |
| `sim.cmd` | Starts a simulated device, as if it were plugged in: a dmxbox, an Art-Net node, an sACN receiver, an Enttec DMX USB Pro, or a MIDI controller with its page in the browser. |
| `publish.cmd` | Makes `Lumenet.exe`, the whole desk in one file. |
| `.github/` | The workflow that makes `Lumenet.exe` after every push to `main` and puts it on the Releases page. |
| `examples/` | The example projects of the desk, which its Load window lists, and an example show file of a theatre console, to import; in `shortcuts/` shortcuts for the console of an example, a file of Export with the Keyboard part only (made from the example, so its keys name buttons of the example's console). |
| `docs/` | The screenshots of the README and the manual. |
| `boxes/` | The five boxes, a folder each ([its README](boxes/README.md)), with `datasheets/` of their parts, `scripts/` (the code the boxes' scripts share: schematic, board, routing, checks, JLCPCB files, drawings, cases, pictures) and `archive/` (the designs with an Ethernet port). |
| `boxes/box4/` | dmxbox 4: the KiCad project (`dmxbox4.*`, its own footprints in `dmxbox4.pretty`), its drawings as PDF, `jlcpcb/` (what JLCPCB needs to make and fit the board), `case_print/` (the case printed in PETG: STL for the printer), `case/` (the aluminium case with its holes, for JLCMC, instead), `3d/` (Blender model and pictures), [BOM.md](boxes/box4/BOM.md) (ordering and putting it together), `firmware/` (its `box.h`, the SDK's board file, `build.cmd` and `flash.cmd`), and `scripts/`, which make the board, the drawings, the pictures and the cases from `circuit.py`. |
| `boxes/box3/` | dmxbox 3, box 4 without DMX IN and MIDI: the same kinds of files as box 4 (no aluminium case). |
| `boxes/box2/` | dmxbox 2, the small box: the same kinds of files as box 4 (no aluminium case). |
| `boxes/box1/` | dmxbox 1, the PIC32 on a through-hole board you solder: the same kinds of files as box 0, and in `perfboard/` its first design. |
| `boxes/box0/` | dmxbox 0, the Pico on a through-hole board you solder, for development and for presenting the desk: the same kinds of files (the Gerbers only for JLCPCB), and in `perfboard/` the first box 0. |

Where things stand: [Verification status](#verification-status), at the end.

---

## 1. Hardware

dmxbox 4 is a board of 86 × 82 mm with two layers, made and fitted by JLCPCB. What to order and buy, and how to
put it together: [boxes/box4/BOM.md](boxes/box4/BOM.md). Drawings: [schematic](boxes/box4/dmxbox4_schematic.pdf),
[assembly](boxes/box4/dmxbox4_assembly.pdf) (where every part goes), [copper](boxes/box4/dmxbox4_copper.pdf).
Pictures: [from above](boxes/box4/3d/dmxbox4_top.png), [at an angle](boxes/box4/3d/dmxbox4_angle.png),
[USB side](boxes/box4/3d/dmxbox4_usb_side.png), [DMX side](boxes/box4/3d/dmxbox4_dmx_side.png).

Every part is on the top side, and JLCPCB solders all of them. The DMX and MIDI sockets sit in the wall of the box,
on cables to the pin headers J4, J8, J5 and J6 (pin n is pin n of the socket).

The box is printed in PETG: a base and a lid, 123 × 127 × 36 mm (wider than the board, for four sockets in a row) ([case_print/](boxes/box4/case_print), how to print
it in BOM.md). The board stands on four posts of the base with M3 heat-set inserts, held by 25 mm standoffs through
its holes, on which the lid is screwed. The USB-C sockets are at the front wall, SW1's keys behind a slot in the
side, DMX and MIDI in the back wall behind the board, and three light pipes bring the LEDs to the lid. Pictures:
[front](boxes/box4/3d/dmxbox4_print_front.png), [back](boxes/box4/3d/dmxbox4_print_back.png),
[opened](boxes/box4/3d/dmxbox4_print_open.png). Instead, JLCMC's aluminium case K119-12063-H7-L130 (120 × 63 ×
130 mm, split into a top and a bottom half) takes the same board, with holes JLCMC machines from
[case/dmxbox4_case.step](boxes/box4/case/dmxbox4_case.step) and its [drawing](boxes/box4/case/dmxbox4_case.pdf):
there the board stands in the bottom half on 15 mm nylon spacers, two of them where JLCMC mills away the floor's
ribs, and the four sockets sit in one row behind the board, the XLRs upright. The 4.5 mm the board has above SW1
keep its spacers clear of the screw channels in the case's corners.

### The parts of the circuit

* **Power:** IN (J1) takes 5 V from the computer or the box before; POWER (J3, through the Schottky diode D1) takes
  it from a charger, and while it does, Q1 cuts IN's 5 V off, so the computer gives nothing. The XC6206 makes 3.3 V.
  OUT (J2) gets 5 V through Q2 and Q3 (two P-channel MOSFETs back to back, so nothing flows back) only when the
  RP2040 sees a device there: its 33 kΩ pull-ups on OUT's CC pins against the next box's 5.1 kΩ give about 0.44 V,
  which the RP2040 measures (GPIO 26, 27). A computer or a charger plugged into OUT by mistake pulls nothing down
  and gets no 5 V. Half the supply voltage goes to GPIO 28, so the desk sees it (PING).
* **USB:** a WCH CH334F hub. Its upstream port goes to IN, port 1 to OUT (the next box), port 4 to the RP2040.
  So each box is one hub deep: USB allows five hubs in a row behind a computer's port, which makes about five
  boxes on one port (fewer when the computer's own port is behind a hub already).
* **RP2040** with a W25Q128JV flash (16 MB) and a 12 MHz ABM8 crystal, as in Raspberry Pi's "minimal design".
* **DMX, isolated:** the DC-DC module (a B0505XT-1WR3, 1 W, 1.5 kV, in Mornsun's SMD package) gives the
  DMX side its own 5 V and ground. Three 6N137 carry the data across the gap: TX (GPIO 14), DE (GPIO 15: low =
  listen, high = send) and RX (GPIO 13). A THVD2410DR drives the line; 470 Ω up on Data+, 470 Ω down on Data− and
  120 Ω between them keep the line at "mark" while nobody drives it, as RDM wants of a controller, and end it at
  the box. A PSM712 guards the line. No track, via or copper crosses the 2.5 mm gap between the two sides.
* **48 V on the DMX socket** (phantom power, when the box is patched into a mixer's microphone input; since
  2026-11-30): the THVD2410DR (TI, the same pins as the ST485BDR before it) takes ±70 V on the line for good,
  ±12 kV of static by IEC 61000-4-2 and runs at up to 500 kbps. The bias and end resistors alone already hold
  phantom power (48 V through 6.81 kΩ on each wire) near 5.7 V on Data+ and 5.2 V on Data−, worked out from the
  circuit and not measured, so the PSM712 does not conduct and the 470 Ω carry about 57 mW of their 100 mW.
  The PSM712 stays for static and surges, where it is rated higher (±15 kV in the air, 24 A by IEC 61000-4-5).
  What still breaks the box is a stiff supply on the line, such as the 24 to 30 V of an intercom on a 3-pin
  XLR: it burns the small resistors whatever transceiver is fitted. Boxes 0 and 1 keep their MAX485 or
  SN75176 with P6KE6.8CA diodes, which hold phantom power near 7 V. Still to do on a built box: 48 V through
  6.8 kΩ on pins 2 and 3 for a few minutes, then DMX and RDM as before.
* **DMX IN:** a second THVD2410DR (U11) that only listens (its DE and /RE are low), its own line bias and end
  (R39 to R41, so an open socket reads as a resting line) and a PSM712 (D7), on the same isolated side; a
  fourth 6N137 (U12) carries what it hears to GPIO 16, where a state machine of PIO 1 reads it. Its socket is a
  3-pin male XLR beside DMX OUT, on a cable to J8.
* **MIDI:** IN through an H11L1 (MIDI senders at 3.3 V give too little current for a 6N137) to UART1 RX (GPIO 5);
  OUT from UART1 TX (GPIO 4) with 33 Ω and 10 Ω, as the 3.3 V MIDI rules (CA-033) want.
* **SW1:** an SMD piano DIP switch (kangshen DSPV08LSGET) with 8 keys at the top edge of the board: the box
  number 0 to 255 (GPIO 18 to 25). Key k from the left adds 2^(k−1), the number printed next to it on the board
  (the switch's own print may count from the other end: kangshen's and JLCPCB's drawings disagree).
* **LEDs:** green USB (GPIO 1), yellow DMX (GPIO 2), red MIDI and RDM (GPIO 3).
* **J7, the service pins:** GND, BOOT (to GND while plugging in: the USB boot loader), RUN (to GND: a restart),
  SWCLK and SWDIO (a debug probe), LOG (the firmware's log, 250000 baud). See BOM.md.

### Pin map

| GPIO | Name | What |
|---|---|---|
| 0 | OUT_EN | high = 5 V on OUT |
| 1, 2, 3 | LED_USB, LED_DMX, LED_MIDI | the three LEDs |
| 4, 5 | MIDI_TX, MIDI_RX | UART1, 31250 baud |
| 12 | LOG_TX | UART0 TX: the log, on J7 |
| 13 | DMX_RX | UART0 RX: the answers of RDM |
| 14 | DMX_TX | PIO: DMX and RDM out |
| 15 | DMX_DE | low = listen (RDM), high = send; the line sends while the RP2040 is off |
| 16 | DMX_IN | PIO: DMX IN, from U12 |
| 18 to 25 | N1 to N128 | SW1, ON = low |
| 26, 27 | CC1_SENSE, CC2_SENSE | ADC: a device on OUT |
| 28 | VSENSE | ADC: half the supply voltage |

### How the files are made

Nothing in KiCad is drawn by hand: a box's `scripts/circuit.py` lists every part (with its LCSC number and who
fits it) and every net, and the scripts make the rest from it. Each box has the scripts below in its `scripts/`
folder, run from there; each says at its top how to run it. Where the parts go is the box's own
(`make_schematic.py`, `make_board.py`, `case_layout.py`, `make_3d.py`); the rest is code in `boxes/scripts` that
every box uses (`schematic.py`, `board.py`, `routing.py`, `checks.py`, `footprintlib.py`, `jlcpcb.py`,
`drawings.py`, `partscheck.py`, `printcase.py`, `render3d.py`), and `box.py` tells it which box it is.

| Script | Makes |
|---|---|
| `make_schematic.py` | the schematic, a title sheet and three A3 sheets (power, RP2040, DMX and, on box 4, MIDI); it refuses to write when two nets would touch or texts overlap |
| `check.py` | compares KiCad's net list with `circuit.py`, and reads the reports of ERC and DRC (`kicad-cli sch erc`, `kicad-cli pcb drc --schematic-parity`) |
| `footprints.py` | the footprints KiCad does not have, in the box's own library (`dmxbox4.pretty`): the DC-DC module (from Mornsun's drawing), the box-number switch (from kangshen's), and the SMD pin header and socket strip with a pad on both sides of every pin, so either kind of staggered legs fits; `make_board.py` runs it |
| `make_board.py` | the board: every part at its place, the outline, the isolation gap, the silkscreen texts, the design rules of JLCPCB |
| `route.py` | the tracks, with FreeRouting, then the ground pours (GND left of the gap, GND_ISO right) and the vias that join each net's pours on the two layers, kept off the printed texts |
| `make_jlcpcb.py` | `jlcpcb/`: the Gerber ZIP, the BOM and the placement file, with the rotations JLCPCB's library wants |
| `make_drawings.py` | the three PDFs |
| `make_3d.py` | the pictures, in Blender from the board exported as GLB, and the board in its cases |
| `make_print_case.py` | `case_print/`: the printed case, base and lid as STL turned as they print (labels also as bodies of their own, for a second color), and as STEP; from where `make_board.py` puts the parts and `case_layout.Printed`. Runs with CadQuery like `make_case.py` |
| `make_case.py` | box 4 only, `case/`: JLCMC's case with every hole, as STEP with its PDF drawing (`case_drawing.py`), from where `make_board.py` puts the parts; `case_layout.py` holds where the board sits in the case. Runs with CadQuery: `uv run --no-project --python 3.13 --with cadquery --with matplotlib python make_case.py` |
| `check_parts.py` | asks JLCPCB's library whether every part is still there and in stock, and what an order of 5 costs |

KiCad 10 is installed for the user (no administrator needed); the scripts that need `pcbnew` run with KiCad's own
Python. As it stands: ERC and DRC have nothing to report, and the board's nets are those of the schematic.

**dmxbox 0** ([boxes/box0](boxes/box0/BOM.md)), for development and for presenting the desk, is a Raspberry Pi Pico in two socket strips on a board of
through-hole parts that you solder, 100 × 62 mm: box 4's DMX side with RDM (6N137 and MAX485 in DIP sockets, a
Recom RKK-0505S/H as the isolated supply, two P6KE6.8CA for protection), the box-number switch (a through-hole piano
switch), three 3 mm LEDs and the service pins GND, RUN and LOG. The Pico's micro-USB is the box's USB socket and its
regulator makes the 3.3 V; it measures VSYS itself (GPIO 29). Its printed case is 70 × 141 × 36 mm.

**dmxbox 1** ([boxes/box1](boxes/box1/BOM.md)) is box 0's board with a PIC32MX270F256B in a DIP-28 socket
instead of the Pico: the same DMX side with RDM, part for part, the box-number switch and the three LEDs, and its
own USB-C socket (GCT USB4085, through-hole), an MCP1700 for the 3.3 V and an 8 MHz crystal. The PIC takes its
firmware from a programmer on J2 (MCLR, VDD, GND, PGD, PGC); all 15 of its port pins are in use, so PGD carries
the log as well and PGC the red LED. It does not measure its supply. Its printed case is box 0's with an opening
for the USB-C socket.

**dmxbox 2** ([boxes/box2](boxes/box2/BOM.md)) is box 3 without the hub and the OUT and POWER sockets:
one USB-C socket, DMX with RDM, the box-number switch, the LEDs and the service pins. Its board is 86 × 66 mm, its
parts keep box 4's names and places, and its printed case is box 4's, narrower (74 × 127 × 36 mm), with the XLR in
the middle of the back wall.

**dmxbox 3** ([boxes/box3](boxes/box3/BOM.md)) is box 4 without DMX IN and MIDI: the hub with IN, OUT and POWER,
DMX with RDM, the box-number switch, the LEDs and the service pins. Its board is 86 × 74.5 mm, box 4's as it was
before DMX IN came, its parts keep box 4's names and places, and its printed case is box 2's, as wide as this board
(83 × 127 × 36 mm), with the three USB-C openings and the XLR in the middle of the back wall.

The first designs of boxes 0 and 1 are in their `perfboard/` folders: the box with the Pico, built on a
perfboard ([boxes/box0/perfboard](boxes/box0/perfboard/README.md)), and the PIC32 box (then called dmxbox 2), drawn
for one ([boxes/box1/perfboard](boxes/box1/perfboard/README.md)); each README there is this file's text about it as it
stood on 2026-11-26, and their firmware is in `firmware/archive/`.

---

## 2. Firmware

### Build

You need the Pico SDK (2.1.0 or newer, with its TinyUSB submodule), an ARM toolchain (`gcc-arm-none-eabi`),
CMake, and Ninja or Make. It is built with Pico SDK 2.3.1 and Arm GNU Toolchain 14.2.Rel1.

**Windows:** `boxes\box4\firmware\build.cmd` does it in one step (it runs `firmware\rp2040\build.cmd 4`, which
builds the firmware with box 4's settings); `build.cmd` in `boxes\box3\firmware`, `boxes\box2\firmware` and
`boxes\box0\firmware` the same for boxes 3, 2 and 0. It expects the tools in the folder `.pico-sdk` in your
user folder, laid out the way the VS Code "Raspberry Pi Pico" extension lays them out:

| Folder in `.pico-sdk` | What it holds |
|---|---|
| `sdk\2.3.1` | The Pico SDK from GitHub, with its submodule `lib/tinyusb` |
| `toolchain\14_2_Rel1` | Arm GNU Toolchain for Windows, from arm.com |
| `picotool\2.3.1\picotool` | `picotool`, ready-made in Raspberry Pi's `pico-sdk-tools` releases on GitHub |
| `tools\2.3.1\pioasm` | `pioasm`, from the same place |

CMake and Ninja are taken from the PATH, or from Visual Studio if it is installed.

**Linux and macOS** (this line has not been run yet):

```bash
cd firmware/rp2040
mkdir -p build/box4 && cd build/box4
PICO_SDK_PATH=/path/to/pico-sdk cmake -DBOX=4 ../..
make -j
```

Both produce `firmware/rp2040/build/box4/dmxbox.uf2` (about 56 KB of code); `build.cmd` also puts a copy into
`boxes/box4/firmware/` as `dmxbox4.uf2`, next to `flash.cmd`. What makes it box 4's firmware is in that folder:
`box.h` (its model number, its name, MIDI and the chain, its pins) and `dmxbox4.h`, the board file for the SDK
(the 16 MB flash, and the crystal given more time to start, as Raspberry Pi advises for the ABM8).

### Flash

**Windows:** `boxes\box4\firmware\flash.cmd` does it with `firmware\rp2040\flash.cmd`, which every RP2040 box
uses. That one takes the `.uf2` file named after it, or else the one in its own folder, so it and `dmxbox4.uf2`
can also be copied together to another computer.

1. A new box has an empty flash, so the RP2040 starts its USB boot loader by itself: a drive named RPI-RP2.
2. A box that runs the firmware is asked to restart into it (DX message `BOOTLOADER`): the script finds the boxes
   by their network adapters (10.1.n.2 is the computer's end of box n) and asks which one if there are several.
   First it asks the box which box it is (PING): another box's firmware goes on only if you say so.
3. If neither works: unplug the box, join BOOT and GND of J7 (a male-male jumper wire), plug it in again.

It writes the file, waits until the box has restarted and then until it answers, showing each step as it goes.

**By hand:** copy `dmxbox4.uf2` onto the RPI-RP2 drive. The RP2040 restarts by itself and the drive disappears.

### Configure

Edit `firmware/common/config.h` for what all the boxes share: the first two numbers of the addresses (10.1),
the Art-Net universe of box 0, the presets and the USB numbers. What one box has of its own (its name, MIDI, the
chain, its pins, how the supply reading is divided) is in its `box.h`: with `BOX_MIDI 0` the firmware has no
MIDI port, with `BOX_CHAIN 0` it leaves OUT's switch alone, with `BOX_DMX_IN 0` it has no DMX IN. The box number comes from SW1: box n is 10.1.n.1, gives the computer
10.1.n.2, plays Art-Net universe n, and is "box-00n" as the USB serial number.

### Check that it works

* **Plug it in.** A new network adapter appears on the computer and gets 10.1.n.2 from the box within a few
  seconds; a MIDI interface "dmxbox 4" appears too.
* **Ping:** `ping 10.1.n.1` is answered by the box.
* **Control:** `dmxbox -H 10.1.n.1 ping` shows the firmware version, the state, which box it is, its number, the
  supply voltage and what the box can do.
* **DMX IN:** `dmxbox -H 10.1.n.1 input` shows whether a console sends, and its first levels.
* **The log:** a 3.3 V USB-serial adapter on J7 (its RX to LOG, its GND to GND) at 250000 baud shows what the
  firmware says: its address and RDM ID at the start, the computer coming and going, the lights RDM found, 5 V
  on OUT switched on and off, a console on DMX IN sending or quiet.
* **LEDs:**

| LED | Meaning |
|---|---|
| green, slow blink | Powered, but no computer uses the box (a charger, a sleeping computer) |
| green, on | A computer uses it |
| yellow, on | DMX goes out (always, with or without a computer) |
| yellow, flicker | Lighting data arriving |
| red, flicker | MIDI or RDM going on |

### How it works

* **Two cores.** Core 0 runs USB, the network, the protocols, RDM, MIDI, the LEDs, the 5 V of OUT and the flash.
  Core 1 works out each DMX frame from the engine and sends it, then carries out the RDM transactions core 0
  handed over, then the next frame. They share the engine under a critical section, and RDM through a mailbox.
* **`dmx_tx.pio`:** break 193 µs, mark after break 17 µs (RDM wants 176 to 352 and 12 to 88 µs of a
  controller), then 250 kbaud 8N2 bytes, fed by DMA. A full universe refreshes at about 43 Hz.
* **`dmx_line.c`:** after each frame, the RDM transactions waiting, for at most 20 ms: the request, and for one
  that gets an answer the driver switched to listening (DE low), the answer read by UART0 RX, the driver back.
  The waits are those of E1.20: an answer starts within 2.8 ms; after a search question the line stays quiet
  5.8 ms; after a lost answer 3 ms. A break before an answer is left out; framing errors mark it as spoiled.
* **`dmx_rx.pio`, `dmx_in_rx.c` and `dmx_in.c`:** DMX IN. A state machine of PIO 1 reads the line at 250 kbaud
  (8 cycles a bit) and pushes every byte with a flag for a low stop bit (a break, or a broken byte); an
  interrupt of core 0 hands them to `dmx_in.c` (in `common/`), which makes frames of them: a break, start code 0,
  up to 512 levels, complete at the next break or at the 512th. Other start codes are passed over; a broken
  byte, or bytes lost while interrupts were off (a flash write), spoil the frame. The desk asks for the last
  frame with the number of the one it has (`GET_INPUT`); a copy taken while a new frame is stored is taken again.
* **`rdm.c` (in `common/`, so the simulator and the tests run it too):** the box is the RDM controller of its
  line. At power-on, and when the desk or an Art-Net program asks, it searches the line: DISC_UN_MUTE to all, then
  DISC_UNIQUE_BRANCH over ranges of the 48-bit IDs, halving a range where several answer at once, DISC_MUTE for
  each light found. It keeps up to 64 lights (the TOD). A request from the desk or from Art-Net goes out between
  two steps of a search, one at a time; its answer goes back to whoever asked. The box's own ID is 7FF0 (a
  number E1.20 keeps for prototypes) and four bytes of the flash chip's serial number.
* **`ctrl.c`:** the DX protocol, with the RDM messages. An RDM request is answered later, when the light has
  answered: the box keeps the session and sequence, and the answer goes to the sender then; a repeat of the
  request meanwhile gets nothing, a repeat after it the answer kept.
* **`artnet.c`:** ArtDmx for its universe; ArtPollReply says it does RDM; ArtTodRequest gets the list,
  ArtTodControl (flush) searches again, ArtRdm goes out on the line as it came and its answer comes back as
  ArtRdm.
* **`midi.c` and `midi_parse.c`:** MIDI IN (UART1, 31250 baud, read by an interrupt) becomes USB-MIDI packets
  for the computer; running status, real-time bytes in the middle of a message and SysEx of any length are
  taken care of. What the computer sends goes out of MIDI OUT.
* **`board.c`:** SW1, the LEDs, the supply voltage, and the 5 V of OUT: switched on once a device has pulled a
  CC pin to 0.2 to 1.6 V for 150 ms, off 20 ms after it is gone.
* **`usb_descriptors.c` and `usb_net.c`:** the box is two USB functions: a CDC-NCM network adapter and a MIDI
  interface. Windows 11, macOS and Linux bring drivers for both. One question of the computer the box answers
  itself instead of TinyUSB: how the blocks of network frames are laid out. TinyUSB up to 0.18 (the version in
  Pico SDK 2.3.1) gives numbers there that Windows has refused since an update of September 2026. The box asks
  for 100 mA: it sits behind its own hub, whose ports may give that much without the computer refusing.
* **`dhcp_server.c`:** hands the computer its address, so nothing has to be configured by hand.
* **`net.c`:** the network stack, about 200 lines: it answers ARP and ping, and receives and sends UDP.
  The box never starts a conversation, so every packet goes straight back to where the request came from.
* **`engine.c`:** two layers, merged:
  * The **cue layer** is driven by the DX protocol. Every channel has its own fade, computed in 16-bit at frame rate.
  * The **Art-Net layer** holds the last ArtDmx data.
  * `output = merge(cue, artnet) × master`, or 0 during blackout.
* **Merge modes:**
  * **HTP** (default): the highest value wins. The Art-Net look is *held* even if the PC goes to sleep,
    until you call `release-artnet`.
  * **Override:** Art-Net replaces the cue layer while packets keep arriving. After 3 s of silence, the
    cue layer takes over again.
* **Presets:** 16 snapshots of the current look, stored in the last 12 KB of the flash with a CRC.
  While flash is being written, core 1 is paused safely (`flash_safe_execute`), and the DMX line just idles for
  about 150 ms, which the DMX standard allows.
* **Losing the computer:** as long as the box has power, it keeps sending the last state.

> **The box's own master and blackout act on every channel.** That is right for dimmers and RGB PARs; with
> moving heads a blackout of the box also sends pan and tilt to 0. Lumenet therefore does its master and
> blackout in the levels it sends, on the light only (see the Fixtures view), and keeps the box's own
> master at full.

### dmxbox 1: the PIC32 firmware

Box 1 has its own firmware, `firmware/pic32`, on the same shared code (`firmware/common`) and settings
(`common/config.h`): the same network adapter, Art-Net, DX protocol, RDM, presets and LEDs; PING says model 1.
One core does everything. The main loop serves USB and the network, works out the next frame while the last one
goes out, and starts each packet on the line; UART1's interrupt feeds the bytes and collects the RDM answers
(`src/dmx_line.c`, its registers in `src/uart1.h`). The break is a 0 sent at 50 000 baud: 180 µs low, then 40 µs
of mark. As on the RP2040, a frame is followed by up to 20 ms of RDM, with E1.20's waits. The PIC has no serial
number, so its RDM ID is 7FF0:0001 (its model) and then the box number in two bytes; and it has no USB boot loader, so new
firmware comes through J2 (the DX message `BOOTLOADER` does nothing there).

**Build:** `boxes\box1\firmware\build.cmd` runs `firmware\pic32\build.cmd`. It needs MPLAB XC32 (free; built with
v6.00) in `C:\Program Files\Microchip\xc32`, the PIC32MX device pack (PIC32MX_DFP, built with 1.7.380) in
`%USERPROFILE%\.mchp_packs\Microchip`, where MPLAB puts it, and TinyUSB, the copy in the Pico SDK
(`.pico-sdk\sdk\2.3.1\lib\tinyusb`); `XC32`, `DFP` and `TINYUSB` can name other folders. It makes
`firmware\pic32\build\dmxbox1.hex` (67 KB of the 256 KB of flash, 38 KB of the 64 KB of RAM) and a copy in
`boxes\box1\firmware`.

**Flash:** a programmer on J2 (an MPLAB Snap, or a PICkit 4 or 5) and the box on USB, which powers the PIC:
`boxes\box1\firmware\flash.cmd` runs `ipecmd`, the command-line tool of MPLAB IPE (installed with MPLAB X IDE),
for a Snap; `flash.cmd PK4` or `flash.cmd PK5` for a PICkit. It has not been run yet: should `ipecmd` want other
options, `ipecmd -?` lists them, and MPLAB IPE's window does the same job. The log comes out of J2's pin 4 (PGD)
at 250000 baud while no programmer is on it.

### Tests on a PC

`firmware\test\build.cmd` (Visual Studio C compiler) builds and runs the test programs; the release workflow runs
them too.

* `test_net` runs the real network stack, the address server, the USB glue, the USB tables (network adapter and
  MIDI, compared with what TinyUSB's own macros make) and the firmware's main program on pretend hardware, with
  lights that answer RDM on the pretend line: ARP, ping, UDP, DHCP, Art-Net, the DX protocol, damaged packets,
  the LEDs, the box number, RDM and DMX IN through the main program, the boot loader (230 checks). It is built
  with box 4's `box.h`, and again with box 3's as `test_net3` (the chain, no MIDI, no DMX IN), box 2's as
  `test_net2` and box 0's as `test_net0` (no chain either): 226 checks each.
* `test_rdm` checks RDM and MIDI without hardware: packets and the coded answers of the search; searches with 0
  to 64 lights, also with IDs from all over the 48 bits; requests, refusals, lights that do not answer, a line
  that never reports back; RDM over the DX protocol (answers that come later, repeats, busy) and over Art-Net; the
  MIDI bytes both ways; DMX IN: frames from the receiver's bytes, and `GET_INPUT` (235 checks).
* `test_line` runs box 1's DMX line (`firmware/pic32/src/dmx_line.c`) on a pretend UART with the simulator's
  lights on the line, time going by in microseconds: frames with their break and mark, the search with 0 to 30
  lights while the frames go on, requests (an answer, a refusal, a light that is not there, a broadcast, a slow
  light, a pulled cable) and an answer too long for the buffer while the PIC stands still (56 checks).

On Linux or macOS use the `cc` lines at the top of `test_net.c`, `test_rdm.c` and `test_line.c`.

---

## 3. PC side (.NET)

Needs the .NET 10 SDK.

### Connection

Plug the box in. There is nothing to set up: the computer gets 10.1.n.2 from the box, and the box is at
10.1.n.1 (n is the number on its switch; the box with the Pico gives 192.168.7.2 and is at 192.168.7.1).

Windows 11, macOS and Linux have the driver for this kind of USB network adapter (CDC-NCM) built in.
So far a box (the one with the Pico) has been tried on one Windows 11 computer only.
Windows 10 has the driver too, but usually does not pick it by itself. The firmware sends a hint that names
the driver. On Windows 11 that hint is what selects the driver; on Windows 10 it is untested. If the device shows as unknown, choose the driver by hand in Device Manager:
update the driver of the unknown device, pick from the list, then Network adapters, Microsoft,
"UsbNcm Host Device". Tablets: iPads and many Android tablets accept USB network adapters, but this box has
not been tried on one.

### Command line

```powershell
dotnet build backend/DmxBox.sln -c Release     # once; gives backend\DmxBox.Cli\bin\Release\net10.0\dmxbox.exe

dmxbox discover                  # ArtPoll: lists every Art-Net node
dmxbox ping
dmxbox set 1 255 0 0             # ch1=255, ch2=0, ch3=0
dmxbox fade 1 0 80 255 -t 3      # 3-second fade, computed on the box
dmxbox preset save 0
dmxbox preset go 0 -t 2
dmxbox master 128
dmxbox blackout on
dmxbox get 1 12                  # what is on the DMX line right now
dmxbox input 1 12                # what a console sends to DMX IN (dmxbox 4)
dmxbox merge override            # or: htp
dmxbox artnet 1 255 255          # one raw Art-Net frame
dmxbox release-artnet
dmxbox demo cues                 # demos for 4 RGB PARs at channels 1-12 (also: demo stream)
```

The tool talks to 192.168.7.1 (the box with the Pico) unless you name another address with `-H <address>` or in
the environment variable `DMXBOX_HOST`: `-H 10.1.3.1` for the box with the number 3, `-H 127.0.0.1` for the simulator.
`dmxbox --help` lists everything. Without building first: `dotnet run --project backend/DmxBox.Cli -- ping`.
In the first seconds after plugging in, `discover` can come back empty: try again. If it stays empty
although `ping` works, let the program through the Windows firewall.

### Library

Reference the project `backend/DmxBox/DmxBox.csproj`.

```csharp
using DmxBox;

using var box = new DmxBoxClient("192.168.7.1");
box.Fade(1, [255, 120, 20, 255, 120, 20], TimeSpan.FromSeconds(2.5));   // two RGB PARs at channels 1-6
box.PresetSave(3);
Console.WriteLine(box.Ping());

using var art = new ArtNetSender("192.168.7.1", universe: 0);           // for effects computed on the PC
art.Send(frame);                                                         // up to 512 bytes, about 40 times per second
```

A rejected request throws `DmxBoxException` (with the box's status, e.g. `BAD_ARG`); no answer after all
retransmits throws `DmxBoxTimeoutException`. RDM goes through the same client: `RdmLights()` (the lights the box
found), `RdmDiscover()` (search again) and `RdmRequest(light, RdmCommandClass.Get, RdmParameter.DeviceInfo)`,
which answers what the light answered (`RdmResponse`, with `RdmDeviceInfo.Parse` for DEVICE_INFO). `backend/DmxBox.Cli/Demos.cs` has a cue demo (box-side fades) and a
streaming rainbow demo (Art-Net).

For other DMX hardware the library has `SacnSender` (sACN, E1.31: data packets with a sequence per universe,
and the packets that end a universe) and `EnttecPro` (the messages of the Enttec DMX USB Pro, both ways).
`ArtNetSender` also sends through a socket shared by many senders, with the Port-Address of a node's port
(`ArtNetSender.PortAddress(net, subNet, universe)`), and `ArtNetDiscovery` gives every port a node has.

### QLC+ (or any Art-Net software)

Add an Art-Net output on the network adapter with the address 10.1.n.2 (that is the box's USB link), for
universe n and IP 10.1.n.1. `discover` (or QLC+'s own scan) should find a node called `dmxbox 4`. QLC+ also
finds the lights with RDM on the box's line through Art-Net (its RDM manager).

To control the lights from a tablet or phone over Wi-Fi, run the lighting program on the computer the box is
plugged into and open that program's remote page on the tablet (QLC+ has a web interface for this). The box
itself cannot be connected to a router.

### Simulator and tests

```powershell
firmware\sim\build.cmd                                  # builds the two box simulators (see below)
firmware\sim\dmxbox_sim.exe --show 12                   # prints channel values as they change
# another terminal:
dmxbox -H 127.0.0.1 fade 1 255 128 0 -t 2

dotnet test backend/DmxBox.sln                 # the client against the simulator, and the desk server
```

The box simulators run the firmware's own engine, protocol and RDM code, built for a PC, with lights on their
DMX line that answer RDM from memory (`rdm_lights.c`: an LED par, a moving head and a dimmer pack, in turn, at
the addresses one after the other):

| Program | Box | sim.cmd |
|---|---|---|
| `dmxbox_sim.exe` | dmxbox 4: one output, channels 1 to 512 | `dmxbox` |
| `dmxbox_sim2.exe` | the same with two outputs: channels 1 to 1024, 513 on is output 2 (no such box: for the tests) | `dmxbox-2-universes` |

`--rdm-lights 5` puts 5 lights with RDM on the line (3 if not given, 0 to 64), `--box 3` gives it the number 3
on its switch (Art-Net universe 3). `--console-port 7001` is its DMX IN: every UDP datagram of 1 to 512 bytes there
is a frame from a console. `--drop 0.3` loses 30 % of control packets in each direction. Use it to test the reliability layer; the test
suite does exactly this. `--host 127.0.0.1` binds the simulator to one address (all of them without it; on
127.0.0.1 Windows does not ask about its firewall), and `--parent PID` ends it with that process. They are
built with the Visual Studio C compiler; on Linux or macOS use `make -C firmware/sim`.

### Simulated devices: sim.cmd

`sim.cmd` at the root starts a simulated DMX device or MIDI controller as if it were plugged into this PC:
the desk (`run.cmd` or Lumenet.exe) finds it by itself. It needs the .NET 10 SDK; the box simulators are
built the first time (and again when the firmware changed), with Visual Studio's C compiler.

```powershell
sim.cmd                        # the devices and the options
sim.cmd dmxbox --lights 5      # dmxbox 4 with 5 lights with RDM on its line (--box 3: its number); also dmxbox-2-universes
sim.cmd dmxbox --console       # with a console on its DMX IN: 24 faders and 8 buttons on a page of their own
sim.cmd artnet --ports 2       # an Art-Net node with two ports (--at 0:0:0, --name "Sim node")
sim.cmd sacn --universes 1-4   # an sACN receiver (--multicast takes the desk's multicast too)
sim.cmd enttec                 # an Enttec DMX USB Pro (--serial 12345678)
sim.cmd opendmx                # an Open DMX USB: the desk makes the line, the simulator checks each frame
sim.cmd music --bpm 128        # a sound input (and output) with a kick drum on every beat (+ and - the tempo, S silence)
sim.cmd apc-mini-mk2           # an Akai APC mini mk2; also nanokontrol2, x-touch-mini, x-touch-compact
```

* **Keys:** U pulls the device out and plugs it in again, Q (or Ctrl+C) ends it; a MIDI controller also has O,
  which opens its page, and a box with `--console` C, which opens the console's. A script can give the keys as lines on the input instead ("u", "q").
* **What each writes:** the levels of each output, port or universe when they change (`--show 16`), and
  what happens: a box its DMX lines, the node the frames of each port and its first poll, the receiver each
  source of a universe with its name, priority and sequence, and when it ends its stream or falls silent
  for 2.5 seconds, the interface its frames and the questions that stop its DMX.
* **How the desk finds them:** a simulator claims its address in `%LOCALAPPDATA%\Lumenet\simulators` (one
  small file each, `DmxBox.SimulatorRegistry`), and says there when its device is plugged in or pulled out.
  The desk reads that folder (`Simulators`, beside its LAN password, so a test desk with its own
  `--Lan:PasswordFile` has its own; `sim.cmd ... --folder` points a simulator there). A simulated box is
  looked for like a box on a USB cable; a simulated node answers the search of the Outputs panel; a simulated USB interface, a
  Pro or an Open DMX, is a serial port "SIM1" in the list. A simulator that was killed is passed over once its process is gone.
* **Where they are:** every box at 127.0.0.1 on three free ports (its DX port is its address, "127.0.0.1:52011"; Art-Net; DMX IN);
  the node and the receiver at an address of their own, 127.0.0.2, 127.0.0.3 and on, at the usual ports
  6454 and 5568; the USB interface behind a named pipe, `lumenet-sim-SIM1` (no serial port can be made
  without a driver; `PipeDmxPort` plays it in the desk, `PipeOpenDmxPort` an Open DMX, whose breaks go into
  the pipe as messages of their own, see `OpenDmx` in the library). None of them is on the network, and Windows does not
  ask about its firewall, except for the receiver with `--multicast`, which listens on every address.
* **MIDI controllers:** a MIDI device "APC mini mk2 (simulator)" (a second one of the same kind "APC mini
  mk2 2 (simulator)") behind a named pipe, `lumenet-midi-MIDI1` (no MIDI port can be made on Windows without
  a driver; `SimulatedMidiPorts` plays it in the desk). Its controls are on a page of its own, which the
  simulator serves at a free port of 127.0.0.1 (`--port` for a fixed one) and the browser opens
  (`--no-browser` does not; O opens it): the pads, keys, faders and knobs of the real one, sending what it
  sends, and the desk's messages read as it reads them (`MidiControllers.cs`: the APC's 128 colors and its
  brightness by channel, the lights of the X-Touch on other notes, motorized faders and rings).
* The box simulator is a C program started by `backend/DmxBox.Sim` (`dmxbox-sim`); the others are C# in that
  program, which `SimulatorTests` runs in the test's own process.

---

## 4. The desk: how it is built

From the sources the desk needs the .NET 10 SDK and Node.js 22:

```powershell
run.cmd            # starts the backend and the frontend; then open http://localhost:4200
```

The development server hands /api and /hub on to the desk program (`frontend/proxy.conf.mjs`). For /api
it keeps its connection to the desk program open (a Node agent that keeps alive), and with it the one to the
page: without an agent the proxy closes both after each answer, and the page's ask of /api/alive every
second made two new connections a second. On the PC the desk was made on, now and then such new connections
failed (ERR_NO_BUFFER_SPACE and ERR_CONNECTION_REFUSED in the console of the page), while the connections
already open went on. That PC also runs out of ephemeral ports now and then (System log, Tcpip 4231 for TCP
and 4266 for UDP, since long before Lumenet). Lumenet.exe serves the page itself and keeps alive anyway.

"localhost" is two addresses, ::1 and 127.0.0.1, and the development server listens on one of them (Node on
Windows puts it on ::1). A browser asks for localhost on one or both, as it sees the network at the moment (a
VPN, WSL or a firewall coming and going change that), and on that PC now and then only on the other one: the
page got ERR_CONNECTION_REFUSED (with the server on 127.0.0.1: ERR_NO_BUFFER_SPACE), while 1000 connections
to a server on either address went through. So `run.mjs` opens the other address too, once the server is
ready, and hands on what comes in there (`twinLoopback`).

Ctrl+C stops both. The desk also works without a box: it shows "Outputs connected: 0" and sends the whole
state as soon as a box answers.

* `backend/DmxBox.Server` is the desk itself. It holds the state (levels, memories, sequences, effects, the
  stack, notes, the project), works out the output and sends it to the boxes through the `DmxBox` library. A
  small clock in it lets time pass about 30 times a second, for the sequences, the stack and the fades of
  the effects. Its settings are in
  `appsettings.json`: the address of the box with the Pico (`Box:Host`, at first 192.168.7.1), whether it
  looks for the boxes on the PC's network adapters (`Box:Discover`, at first true), the projects folder
  (`Projects:Folder`), the folder of the examples (`Projects:Examples`, at first `examples` beside the
  program), the built page it hands out (`Ui:Folder`), the file with the LAN password (`Lan:PasswordFile`)
  and the autosave file (`Autosave:File`; the autosave's own settings go beside it). The page's
  `index.html` goes out with `Cache-Control: no-cache` (asked anew every time, a short answer with its ETag):
  without it a browser could keep an old one for days after an update and load the old page's files, which
  have other names; those files may be kept.
* **The contract of the hub** (`frontend/src/app/desk/hub-contract.ts`) is written by the desk program's
  tests (`DmxBox.Tests/Api/TypeScriptContract.cs`): every method of the hub with its parameters and its
  answer, every message of `IDeskClient`, and every type that goes over the wire, in TypeScript, as the
  JSON of SignalR has them; the texts that may only be one of a few (the target of a step, a state) are
  unions taken from the C# constants. A type named with "Sent" is what a page sends: it may leave out
  what the desk program fills in by itself. The page's connection (`desk-connection.ts`) takes every
  name and type from it, so a change on one side that the other does not follow is an error of the page's
  build, and `ThePageHasTheContractOfTheHub` fails while the file is not what the hub is now (CI too).
  After a change of the hub: `dotnet test backend/DmxBox.sln --filter TypeScriptContract -e
  LUMENET_WRITE_CONTRACT=1`, then the page's build says where the page has to follow. The page keeps
  its own types beside it (with their notes, and fields an older desk program may leave out); where
  they meet the contract, the build checks that they fit.
* **No page holds up the others** (`Api/DeskHubLifetimeManager.cs`): SignalR finishes a send to all pages only
  when every page has taken it in, and a page may leave 64 KB unread before its sends wait. So a page that
  stopped reading (a tablet's tab in the background, a frozen browser) held up the key presses of every page
  and the playback of all of them, for 9 s in a test. The hub's own manager hands a message to every page and
  returns at once (each page still gets its messages in order), and sends each page a ping every second
  behind what it has: a page whose ping has waited 10 s (setting `Hub:LetGoAfter`, in seconds) is let go,
  so what waits for it stays small, also for a page that reads a trickle and falls ever further behind. It
  connects again by itself with the whole desk once it reads. (A page that read nothing at all was closed by
  the server itself after about 9 s in the tests.) `SlowPageTests` keeps both.
* **Universes:** a project has 1 to 16 (`Desk.Universes`, project file version 5: `universes`; more than 8,
  version 14); the channels are numbered on through them inside, 1 to 8192, and the arrays are made for 8192
  once. The user never
  sees that number: the page and the desk's messages write a channel 1 to 512 in its universe, "113 (U2)"
  for channel 625 (`frontend/src/app/desk/universes.ts`, `Desk.ChannelLabel`).
* **512 memories, effects and sounds** (`Desk.MemoryCount`, `Effect.MaxEffects`, `Sound.MaxSounds`): the desk
  program always has them all, and each device shows as many as its Settings say (`memoryCount`,
  `effectCount` and `soundCount` in `desk-settings.ts`: 8 to 512, at first 128, 64 and 64). `shownMemories`,
  `shownEffects` and `shownSounds` of the store bound the page keys, the views, the lists, the MIDI list and
  the page shortcuts; a list of steps offers an effect or a sound above the count that exists
  (`effectChoices`), and a control of the console keeps its number. A project file is version 14 only when
  the project uses more than 8 universes, a memory above 128, an effect or a sound above 64, or a cue at a
  time of the timecode (`ProjectFormat.Limits.cs`, `BeyondVersion13`); otherwise it keeps the version it
  would have had, so an older desk refuses only what it cannot hold.
* **Rows of faders on Main** (Settings: None, 1, 2 or 4 of each kind, `RowCount` in `desk-settings.ts`): the
  sections stand in a column of their own (`.faders` in main-view), whose rows main-view.ts writes as
  `--rows`, `minmax(auto, Nfr)` for a section of N rows. A section's `min-height` (main-view.css, from
  `--fader-rows`) is its rows at their lowest: the strip's level, key and note, measured in the browser, and
  a fader of 50 pixels; a channel section with U keys has their height above. The rows of a section share its
  height alike while every row after the first has its line inside its share, so with several rows each is
  given that room. When the sections need more than the window, the column scrolls up and down; the side
  stays. On a phone the column is `display: contents`, as the side is. A kind with None has no section, and a
  page of it is one row (`channelsPerPage`, `memoriesPerPage`, `effectsPerPage`, `soundsPerPage` in the
  store), for the page keys, the shortcuts and the MIDI slots. With a fixed channel size and channels None,
  a row is the whole size. ↺ of the Main view part of Settings: `resetMainView` and `mainViewUsual`
  (`mainViewPart`: the fields from the channel size to the keys of the independents).
* **Sequences** play themselves the way the stack is played (Add, Release, effect steps), but from the clock
  alone, so that nothing of a run is kept and loops, random orders, the speed and Rate work as they always
  did. `SequenceTimeline.At` goes through the steps of the round from its start (each round starts afresh,
  as the stack does round from its last step) and through the rounds before as far as a step of them can
  still be on its way down (at most 4 × steps + 64 steps back), with the stack's rules (`OnAfter`). The
  moment it gives: the step played last and how far it has come in (a release: in its down time), the steps
  on before it and now, and the steps on their way down, each with the steps that had come on after it
  (`Going.Over`: the faders those held were theirs). `Desk.Sequences.cs` makes the light of it: the faders
  the steps hold, the later step's level where two use the same channel, memory or effect
  (`SequenceLooks`, the stack's `Fader`), between faders the highest. A step without Add rises from what
  was on in its up time, and what falls goes with the steps that went, each in its own down time (the
  crossfade without a dip, as before); a step that adds and a release change what is on in their own time.
  A sequence without Add, releases or effects plays exactly as before. One frame needs the moment of a
  sequence for its light, its effects and the attributes: `KnownMoment` keeps it while the sequence, its
  time and its seed are the same. The page gets the steps that are on in `Playback.SequenceOn`.
* **Boxes:** `BoxNetwork` keeps a `BoxLink` (a thread of its own, 40 rounds a second) for every box it looks
  for: the one of `Box:Host`, the ones the project lists (`boxes` in the project file), and 10.1.n.1 for
  every adapter of the PC with an address 10.1.n.x, where a box with the number n on its switch gives the PC
  10.1.n.2. A box says its outputs in its ping (channels / 512). `BoxWiring` says what each output plays:
  while the project lists none, the boxes that answer in their order (192.168.7.1, then by address), each
  output the next universe; else as the list says, and a box that is not on it plays zeros. A link sends one
  SET of 512 per output, so that no packet is split on the way. The pages get all boxes at once
  (`BoxesChanged`), and `SetBoxes` changes the list (undoable). A test desk beside the real one gets
  `--Box:Discover=false`, so it never finds the real boxes.
* **The box's own master and blackout:** the desk's output already has the master, Black out (light only,
  attributes kept), solo and the limits in it, so a link sets the box's own master to 255 and keeps its own
  blackout (which darkens everything, attributes too) off. A link pings its box 10 times a second; a ping
  that finds the box's blackout on means its button was pressed: the link switches the desk's blackout over
  (`Desk.ToggleBlackout`), sends the frame, and only then switches the box's own blackout off, so the light
  does not flash. Without a desk program the button darkens the box by itself, as the firmware has it.
* **Outputs besides the boxes** (`OutputPlan`, `outputs` in the project file, no new version; undoable,
  locked while the stack is live, kept by New like the boxes): Art-Net nodes, sACN and DMX USB interfaces,
  each with ports that play a universe at an address (the 15-bit Port-Address of Art-Net, the universe of
  sACN). `OutputNetwork` (a hosted service, beside `BoxNetwork`) plays them and keeps their states
  (`OutputsChanged`; `GetOutputs`, `SetOutputs`, `FindArtNetNodes`, `GetSerialPorts`, `GetNetworks`). The page
  shows the boxes and these outputs in one table, the Outputs tab of Settings (`outputs-panel`: a line for each
  output of a box and each port of the others; it asks for the networks,
  the serial ports and the nodes only once the page is connected, and adds nothing that is in the list
  already, `alreadyListed` in `outputs.ts`; the top left, `outputs-status`, only counts
  them). `FindArtNetNodes` takes a second and a
  half and answers as a stream of one (`DeskConnection.ask`): SignalR takes one call of a page at a time,
  and a call that long would hold up that page's faders and keys, while a stream runs beside them. The
  packets are in [section 6](#6-art-net-sacn-and-the-dmx-usb-pro):
  * `NetworkOutputs`, one thread of 40 rounds a second for Art-Net and sACN: a port sends when its 512 levels
    change, twice more in the next rounds (a lost packet is made up), and every 0.8 s while they stay the
    same (sACN receivers give a source up after 2.5 s). A port at Off sends nothing. It polls every unicast
    Art-Net node every 2 s (`ArtNetSocket`: one socket, bound to port 6454 with the port shared, else any
    port, and a thread that keeps the latest ArtPollReply of each node; answered within 5 s means
    connected). A broadcast goes to the directed broadcast of the chosen network (`ThisPc.Networks`, with
    their masks), a multicast out of the chosen adapter (`MulticastInterface`); the networks of the boxes'
    cables (10.1.n.x, 192.168.7.x) never count. sACN (`SacnSender` in the library) has one sequence number
    per universe and the CID of `sacn-cid.txt` beside the LAN password, made at the first packet; a
    universe that stops (Off, taken out, the program ending) gets three packets with Stream_Terminated.
  * `UsbLink`, a thread for each USB interface (System.IO.Ports, which works on Windows, Linux and macOS;
    framing in `EnttecPro` in the library): label 10 (serial number) once after the port opens, because
    every other question but label 3 stops the interface's DMX, then label 6 frames on change and once a
    second, label 3 (parameters) every 2 s; answered within 5 s means connected. The list of ports (each
    second) and a failing write tell that it was pulled out; it opens again when it is back. The baud rate
    is a dummy value to these interfaces (115200 here).
  * `OpenDmxLink`, a thread for each Open DMX USB (see section 6): a whole frame every 30 ms, with or
    without a change, as nothing on the interface repeats it; "sending" while the port is open, as it
    cannot answer.
  * **dmxbox and Art-Net:** `SetOutputs` refuses Art-Net to the address of a box (192.168.7.1, 10.1.n.1 and
    every box the desk looks for, `BoxNetwork.IsBoxAddress`), and a node that answers as "dmxbox..." gets no
    frames (state "conflict"), so one box never gets DX and Art-Net at once.
  * Settings for a test desk: `--Outputs:Bind=127.0.0.1` sends from loopback only (no broadcast, no
    multicast), `--Outputs:ArtNetPort`, `--Outputs:ArtNetReplyPort` (0: any port) and `--Outputs:SacnPort`
    send to pretend receivers. The tests use these.
* **Export, Import and backups:** the file of Export is one ZIP (`SoundPack.cs`, its version 2):
  `lumenet-export.json` (`format`, `version`, `name`, `parts`), a JSON file for each part (`project.json`,
  `stage.json`, `settings.json`, `keyboard.json`, `midi.json`) and the sound files of the project in `sounds/`.
  The page still makes one text of Export (version 1 of "lumenet-export" with every part in it, `transfer.ts`)
  and sends it to `POST /api/export/pack?name=`; `POST /api/import/unpack` takes the sounds of a ZIP into the
  store and gives its parts back as that text. A ZIP of before 2026-11-26 (the text at its top and "<Name>
  sounds/") and a text of Export as a file of its own are still read. Import asks for the file first and lists
  the parts it holds (`partsIn`); a ZIP goes to the desk program as soon as it is chosen. A backup is the same
  ZIP with every part: `Backups.cs` writes it into the folder that `backup.json` names (beside the LAN password;
  `GetBackup`, `SetBackup`) as "Lumenet backup - <Project> - yyyy-MM-dd HH.mm.ss.zip", first under ".partial"
  so that a sync never takes half a file, and deletes the oldest files of that name beyond the number to keep,
  never another file. The page on the PC asks for it (`POST /api/backup?name=`, from the PC only), with Back up
  now and after a Save (`DeskBackups.afterSave`). Google Drive for desktop is found as `<drive>:\My Drive`, or
  `My Drive` or `Google Drive` in the user's folder.
* **Workspaces of QLC+** (`Import/QlcWorkspace.cs`, `QlcImport.cs`, `QlcImport.Console.cs`): the file has no
  schema; the reader follows what QLC+ 4.0 to 5 write (its classes Doc, Fixture, Scene, Chaser, EFX, RGBMatrix,
  the VC widgets), by local names, so the namespace of 4.12 and later does not matter, with DTDs ignored and
  nothing read from outside. A workspace names a fixture's kind only by maker, model and mode, and the kinds
  are what the page reads anyway: `project/qlc-workspace.ts` lists the kinds, finds them in QLC+'s library
  (`libraryList('qlcplus')`, then the fixture's file) or in `.qxf` files the user adds (source `qxf:<file>`),
  and sends them with the text (`ImportQlcWorkspace(fileName, text, kinds)`); a kind with another number of
  channels is not used. The builder gives memories and effects in the order the virtual console plays the
  functions, then the file's; scenes with the same levels share a memory only when a first build ran out of
  memories (a second build then shares). The stage takes the 2D monitor's places (meters, X and Y, or X and Z
  where QLC+ 5 uses a third dimension), scaled so that neighbours stand about a square apart; heads it does
  not place go to the nearest free half squares. The console: a panel for the loose widgets, each top frame
  and each page of a frame with pages; 50 pixels a square, runs of empty columns and rows squeezed to one,
  16 by 10 tiles, and the nearest free place for a widget whose squares are taken. A file is untrusted, as any
  device with the LAN password may send one: at most 16 million characters and elements 256 deep (checked by a
  reader before the document is built, as .NET goes down an element's text by recursion; the reader takes only
  the text right in an element), frames 16 deep, 32 pages to a frame, places and sizes up to 100,000 pixels,
  channels checked without an overflow, no more lights than a plan has, and only the steps, cues, parts and
  effects that can be kept are worked out, so a hostile file is refused or imported in a moment.
* **Updates** (`Update/AppUpdate.cs`): `CheckUpdate` asks `api.github.com/repos/<Update:Repository>/releases/latest`
  (User-Agent "Lumenet/<version>" and nothing else; an answer counts for 2 minutes), and `InstallUpdate`
  downloads its `Lumenet.exe`, checks the size and the `sha256:` digest that GitHub gives, and hands it to
  `ISelfReplace`. Both answer as streams, so that a slow GitHub holds up none of the page's other calls, and
  `InstallUpdate` says how far the download is (`UpdateStep`). Only Lumenet.exe has an `ISelfReplace`
  (`backend/Lumenet/SelfReplace.cs`): it renames the running exe to `.old` (Windows lets a running program's
  file be renamed), moves the new one in, starts it with the same command line and `--Update:WaitFor=<pid>
  --Tray:OpenPage=false`, and ends a second later; the new one waits for that process before it takes the
  signal of the first Lumenet and the port, and deletes `.old` once it runs. The repository comes from the
  release build: `Lumenet.csproj` writes `$(GITHUB_REPOSITORY)` into the exe as AssemblyMetadata "Repository"
  (`BuiltIn.Adjust` makes it the setting), so the sources name no owner; `--Update:Repository=owner/name`
  gives one by hand. A page that finds a desk program of another version after a reconnect loads itself again
  (`DeskStore.refresh`), as its files are those of the other version.
* **Settings** has a tab for each part (`settings/settings-tabs.ts`): the fragment of the address names it
  (`/settings#keyboard`), so links and shortcuts open a tab, and `/keyboard` leads to that one. The tabs
  stand in the middle, and so do their sections of 760 pixels at most (`settings-view.css`): General two
  side by side (one under the other on a phone), every other tab one; the panels themselves take the width
  they are given.
* `frontend/` is an Angular app. It only shows the desk and passes on what you do, over SignalR (`/hub/desk`).
  Because the state lives in the backend, reloading the page loses nothing.
  * **Zoom** (Settings, per device, 50 % to 200 %) is CSS `zoom` on `<html>` (`DeskSettings`), and the same
    number as `--zoom`. The style sheets have plain sizes; what zoom does not reach is made up for: window
    units are divided by it (`calc(100dvh / var(--zoom))`), the window classes "medium", "narrow", "mobile" and
    "phone" are worked out from the limits of `desk-types.ts` times the zoom (`DeskStore.followWindowSize`),
    two parts that go by their own width use container queries (the top bar, the live values of an
    effect), the rows of faders and the console's grid get their width from a watcher of sizes instead
    (`lmMeasuredWidth`, `shared/measured-width.ts`: `--rows-w`, `--room-w`; as size containers they made the
    browser work out the style of every strip again, several times on every frame of a fader that moves),
    and code that turns rectangles (window pixels) into lengths of the page divides by `pageZoom()`
    (`shared/zoom.ts`). The pointer and the rectangles agree in every zoom, so faders and drags need nothing.
  * **Faders that move cheaply:** the rows of a fader section lie over their column, out of the section's
    grid (`position: absolute` with `grid-area: 1 / 1 / 2 / 2`, `channel-section.css`, `memory-section.css`;
    in the flow on the mobile layout). In the grid, every change of a fader (its level's number, its lit
    slot) made the browser lay out every strip of the section again, about 8 ms a frame on Main; out of it,
    under half a millisecond.
  * **Windows** are `<dialog>`s opened with `showModal`. Each has `lmDialog` (`desk/dialog-dismiss.ts`),
    which asks the component to close it (`dismiss`) on a press that begins and ends outside the window, and
    a ✕ of the class `dialog-close` (styles.css) at its top right; Esc closes it as the browser does.
  * **Text can be selected** everywhere, as on any page (the owner's wish; the body had `user-select: none`
    and some views turned it back on). What is pressed or dragged sets `user-select: none` itself:
    `button` (styles.css), the fader (`:host`), the links of the top bar, the stage plan, the color field,
    the position pad, the preview canvas of an effect and the grips of the stack. The Memories table lets
    a double click open its fields without selecting the cell's digits (`onTableDown`: the second press's
    default is prevented); a drag still selects its levels.
* The backend listens on every network card (`Urls` is `http://*:5080`), but serves another device only while
  LAN is on and only with the password; while LAN is off it closes such a connection before reading it. Two
  more rules keep other websites that are open in a browser from operating the desk: the backend answers only
  to the names of this PC (`AllowedHosts`, plus this PC's own addresses and computer name), and the hub only
  to the pages listed in `Server:AllowedOrigins`, plus the page the backend hands out itself. With `Urls` set
  to `http://localhost:5080` the desk stays on this PC for good.

### The console

The Console view's pages of controls are a part of the project, like the stage plan: the desk program keeps
them (`VirtualConsole/ConsolePlan.cs`, `Core/Desk.Console.cs`) and checks them whole (the grid of 16 by 10
squares, no control over another, numbers unique in the console, what each kind may drive), and the page
sends them whole (`SetConsole`, one step of the history for changes in quick succession, as while a control is
dragged). In a project file they are "console" (version 12; 13 with a Sound to light, kind "music", a button of
the mode "beat", or a clock without its "click" or "hold"); a light or a group is named by its place in the
plan's lists, as in the steps. The groups of buttons are a list of the plan (`Groups`: those made in the
Groups window, then every group a control names), so that a group can be made before a button is in it. What the controls do is the page's (`desk/store/desk-store-console.ts`): a
button switches the desk's own memory fader, channel, group, effect or sound as their keys do, so its lamp is
the desk's state and needs no state of its own; a group of buttons switches the others off; a flash and a solo
hold while the button is held, a solo through `HoldSolo` as SOLO UP does. The clocks and the buttons of the
beat are what runs: when each clock was started and where it paused is the desk program's (`PressConsoleClock`
starts, pauses and lets it go on, `ResetConsoleClock` puts it back, `StartConsoleClocks` for a group,
`ConsoleClocksChanged` with how long each has run and whether it is paused; the page asks for the reset after
a hold of `CLOCK_HOLD_MS`, one second), and so is which buttons of the beat are lit (`SetConsoleBeat`, which
puts out the others of its group, `ConsoleBeatsChanged`). A project opened or new has none started and none
lit; a page fetches both again after every `DeskChanged`. A button is the key console.12 and
a key of a matrix console.12.2.3 for `actionWithId` (desk-actions.ts), so shortcuts, MIDI and OSC press them
through the page like any key, and `momentary` makes a shortcut or a MIDI key hold a button that flashes. A
fader of the console is fader.console.12.3 for MIDI and OSC (`ControlTarget`, `FaderKind.Console`): the desk
program looks it up in the console (`IMidiDesk.ConsoleFader`) and moves a fader of the desk itself, with
pickup and motors as for its own; one of a group of lights, a light or a pad only the page can move, so
`MidiPageFaders` sends it to the page that presses the keys (`MidiFader`), which says where those faders
stand (`ReportMidiFaders`, as the lamps). Sound to light, below, flashes the buttons of the beat through the
same page (`MidiControl.FlashBeat`, `ConsoleBeat`). The
view (`console/`) fits the grid into the height the window has under it, measured, so that a tablet in the
mobile layout does not scroll; on a phone the squares keep 46 pixels and the grid scrolls sideways.

### Sound to light

`Sounds/SoundToLight.cs` is a hosted service. Four times a second it looks at the console: every input that a
Sound to light control names (`ConsoleControl.Input`, empty for the PC's default recording device; an output,
what the PC plays on it, as `output:` and its name, `output:` alone for the default output, see
`SoundSource`) is heard once, one no longer named is closed, and one that is not there or failed is tried
again every two seconds. `ISoundCapture` hears them: `WasapiSoundCapture` (NAudio's `WasapiRecorderBuilder`,
shared mode, an output in loopback, any sample format mixed down to one channel; `DefaultInput` is Windows'
default capture device, `DefaultOutput` its default render device for multimedia, where the desk's sounds go
unless Settings name another) and `SimulatedSoundCapture` (sim.cmd music, 32-bit floats at 48 kHz in a pipe
`lumenet-music-MUSIC1`, an input and an output of the same name, heard by one desk one way at a time; its
first is the default of a desk that has no other). Windows gives an output's sound only while something plays
on it: `SilenceBetween` fills a gap longer than 50 ms with silence (looked at every 20 ms, a second at most
at once), so that the bars fall and the flashes end. A desk with `Sound:Output=none` hears only the simulated
ones, never a microphone.

* **Beats and tempo:** `BeatTracker` works on frames of 2048 samples, one every 512 (about 11 ms at 48 kHz).
  The bars are the lows (40 to 160 Hz), middles (to 2500) and highs (to 12000) against the loudest band of
  the last seconds; the spectrum (`Spectrum`) is 32 bands from 40 Hz to 16 kHz, a 32nd of the octaves
  between each but one bin at the least (so the lowest 11 are a bin each, 23 Hz at 48 kHz), each against the
  loudest of them in the last seconds (45 dB below it at 0), to two decimals. A frame's hit is the dB its 26 bands of a third of an octave (30 Hz to 12 kHz) gained
  over the frame two before, added up, from 60 dB below their loudest. Four times a second the hits of the
  last 8 s, less their mean over 0.2 s around and none below 0, are correlated with themselves; the beat is
  the period of 0.25 to 1 s whose multiples up to 2.5 s add up to the most correlation, weighted by a
  Gaussian in octaves around 0.5 s (one octave wide), found to 0.01 %, once the hits are strong enough
  (`LeastStrength`, their RMS 5 dB; a steady tone has 1) and the mean correlation at its multiples is 0.08
  or more (`Sure`; hiss has less). It is taken into 79.5 to 160.5 BPM, or kept a little beyond (75.5 to
  169.6) while within 3 % of the tempo there is, and the tempo changes when 3 in a row agree within 1 BPM
  (in the octave of the newest), by 2 BPM or by 1 once 4 agree. With a tempo the beats come on its grid:
  placed first on the beat's own period among the hits of the last 4 s (each beat back counting 0.8 of the
  one after), then every look half the way to the nearest place on the finer of the beat and the period
  found (a beat of 87 for music at 174 keeps to its kicks), each given one frame after its time unless the
  newest 512 samples are below -55 dBFS. The grid is dropped after 4 s without a tempo within 3 % or a
  second of silence; before it, and without it, a beat is a rise of the lows below 200 Hz, in dB over the
  louder of the two frames before (from 50 dB below their loudest), at a peak above the mean and 1.5 times
  the spread of the rises of the second before, 6 dB at the least, 0.2 s after the beat before, louder than
  -55 dBFS. The tracker of before (only the rises of the lows, the tempo from the intervals between them)
  found 53 beats in a mastered 158 BPM song of almost 4 minutes and gave 105 BPM after 100 s.
* **Flashes:** while an input is on, each beat flashes the lit buttons of the beat (`Desk.GetConsoleBeats`)
  that follow a Sound to light of it (`ConsolePlan.SoundToLightOf`: the one `Music` names, else the first of
  the console) and whose beat it is (`Every` 1, 2 or 4). `MidiControl.FlashBeat` sends `ConsoleBeat(id, true)`
  to the page that presses the keys, which flashes what the button drives as a flash button does
  (`beatConsole`; a key of the desk is pressed), and a quarter of a beat later in the input's own time (80 to
  200 ms; 120 ms before the tempo is known) `ConsoleBeat(id, false)` goes to the same page. Without a page on
  the PC nothing flashes.
* **Rate:** the tempo, at each change and on every 4th beat (so that a RATE lit later takes it), goes to
  `Desk.SetRateTempo`, which sets the rate only while RATE is lit, as TEMPO does. It is the tempo of the first
  Sound to light of the console whose `Tempo` counts and whose input is on and has a tempo.
* **On and off** are per input (`SetSoundInput`, a press on its control) and for every input
  (`SetSoundToLight`, the key `sound.light`); every input is on when the desk starts. `SoundToLightView`, for
  each input its name, on or off, its state (`listening`, `missing`, `failed`) with the problem, the bars,
  the 32 bands (`Bands`, none while it is not heard), the beats and the BPM, goes to every page (`SoundToLightChanged`) up to 15 times a second and at once on
  each beat; `GetSoundInputs` lists the inputs and then the outputs of the PC for the settings of a control
(`SoundInputChoice.Output`). The page shows it with
  `ConsoleMusic` and `SoundMeter`: 3 bars (`ConsoleControl.Bars`, "bars" in the file only when not 3) are
  the lows, the middles and the highs; 8, 16 or 32 are the bands, each bar the loudest of its share of them
  (`spectrumBars`).

### Effects

An effect is no list of steps: the desk program works it out anew for every frame, from its shape and the
time. The rules of how it mixes with the rest stand at the top of `Desk.Effects.cs`.

* **Where:** `Effect.cs` is an effect as the project keeps it (number 1 to 64, kind, shape, its lights or a
  group, speed, size, spread, direction, order, blocks, wings, fades, colors, a center or a point) and its
  check. `EffectRig.cs` finds its lights in the stage plan, the channels it plays on each (the dimmers and
  the colors of every cell, pan and tilt with their fine channels, a shutter, a color wheel) and each
  light's place in the run. `EffectEngine.cs` holds the shapes, waves, colors and patterns, as plain
  functions of the phase. `Desk.Effects.cs` plays the effects and mixes them in, frame by frame with the
  classes of `Desk.EffectFrames.cs`; `EffectPlayback.cs` is what the pages get.
* **Effects 2 (2026-12-02, the plan of the owner's artifact, steps 1.0 to 4.0):**
  * **Mixing:** `Effect.Blend` is "" (as its kind does), "add", "mask" or "subtract" (a movement and an
    intensity on an attribute: "" or "add"). `EffectFrame.PutLight` goes in three passes: the intensities
    that mix as usual, the colors and patterns that mix as usual (in the order they started), then every
    effect that adds, masks or subtracts, in the order they started, on the light of each cell as RGB
    (`LightState.BlendLight`, the cell's color back from its channel shares by `FixtureLooks.ColorOfCell`).
    So the old effects mix exactly as before.
  * **Patterns:** wipe, checker (by `EffectPixel.Column` and `Row`, the ranks of the places of all pixels),
    spiral, fire (smooth noise, `Noise`) and rain (lanes by the place across the fall). Bars and rings take
    all colors but the last in turn; sparkles take each one of them.
  * **Movements:** square, triangle and drawn go round their points at an even pace (`AlongPath`; drawn:
    `Points`, a Catmull-Rom curve with `Smooth`), Lissajous by `PanSwings` and `TiltSwings`; `Width`,
    `Height` and `Rotation` act on every shape. `UsesPan`/`UsesTilt` count a rotation.
  * **Timing:** `EffectEngine.RunAt` turns the cycles since the start into those a shape takes: the
    `Offset` added, held at the end once it has run its `Times`, there and back with `Run` "bounce".
    `PreviewEffect` samples a round (`RoundOf`: two cycles there and back, 96 frames) and says so in
    `EffectPreview.Cycles`; it loops whatever the times.
  * **Attributes:** an intensity with `Attribute` (zoom, focus, iris, gobo, goborotation, prism, strobe,
    temperature, frost) finds its channel by the name of the library's channel (`EffectAttributes`), the
    strobe also at the letter S, and puts it between `Low` and `High` in `EffectFrame.PutAttributes`, after
    the faders' attributes: taken over by the fader, or swung around the rest's value when it adds.
  * **Layers:** `Effect.Layers` (up to 3), each an `Effect` checked as a layer (its number, name, speed,
    fades, run and times its effect's, no layers of its own, `SpeedFactor` 0.25 to 4). `_rigs` keeps a rig
    per layer; `EffectFrameAt` makes an `EffectNow` per layer (cycles times the factor plus its offset, its
    size and spread scaled by the live ones), sorted by the start and then the layer.
  * **Following the sound:** `Follows` (level, bass, mid, treble, beat), `Input` (as a Sound to light names
    it), `Changes` (level, size, spread) and `Depth`. `SoundToLight` hears the console's inputs and
    `Desk.FollowedInputs()`, and tells the desk what each hears on every buffer (`Desk.HearSound`, under a
    lock of its own); a beat fades with a time of 0.12 s and is dark from about 0.36 s on (`BeatEnds`, 5 %:
    without an end the light crept on at the lowest levels until the next beat, where the cells of an RGB light
    show their colors apart, a dim white red on one cell and green on the next), and nothing heard for 0.5 s is
    silence.
* **Time:** the phase counts cycles since the start, at the effect's speed in cycles a minute (BPM), times
  the tempo / 120 while Rate is lit. A change of the speed or of the tempo goes on from where the effect is.
  Each light runs the phase moved on by the spread times its place in the run (order, blocks, wings,
  direction). The random shapes take a hash of the effect's seed, the light and the cycle (`Random01`), so
  that every output gets the same value at the same moment.
* **A frame:** `GetOutput` first gives the light of the faders, memories, sequences and the stack, highest
  wins, as before. Then the intensity, color and pixel effects (`EffectFrame.PutLight`): each light is read
  once from that output (`LightState`: its dimmers, or else the strongest color of each cell, as its
  brightness, and its colors as shares), changed, and written back once. Then solo, the limits, the master
  and Black out, on light only. Then the attributes, the latest taking precedence for each part of a
  light on its own (where it points, its color wheel, the rest: `PlanRoles.AttributePartsOf`), and on them the
  movement effects (`PutAttributes`): pan and tilt from where the head points, in 16 bits where its kind
  has fine channels. An intensity effect opens the closed shutter of a head from a library; a color effect
  turns a color wheel to its nearest slot. A color effect lights a light the rest leaves dark (under 16 of
  255, `DarkBelow`) up to its fader, blending smoothly into the brightness of a light just above that
  (`LiftOver`), opens its shutter where it gives the light, and leaves the brightness of a lit light alone;
  a light an intensity effect plays (`Pulsed`, also at the bottom of its wave) it only colors. Every output
  works the frame out at its own rate, a box 40 times a second.
* **Playback:** each effect has a run (`EffectRun`): whether it runs, its fader (and the move of it its key
  started), its live speed, size and spread. Like the faders it is no part of the project: not saved and no
  step of Undo. The fader from 0 starts the effect at once, at 0 it stops; it says how much of the effect
  there is, and for a movement around a center of its own also how far the heads have gone there. The key
  moves the fader up to full in the fade-in time and down to 0 in the fade-out time (from half way in half
  the time); `SettleEffects` moves it on every tick of the clock, and the pages hear of every move as of a
  fader the stack moves. The live values hold for this run; Reset takes the stored ones again, and Keep
  stores them (a change of the effect, one step of Undo). The effects cannot be changed while the stack is
  live; their playback can.
* **The stack:** a step of the kind effect moves the effect's fader as a memory step moves a memory's: up in
  its up time, which starts the effect, and down in the down time of the step that takes it off, which stops
  it at 0. The stack's fader of an effect is `Fader(Memory: false, Number, Effect: true)`: it gives no light
  to the crossfade, and Add and Release work for it as for the others.
* **Sequences** play an effect without moving its fader. `AddSequenceEffects` gives each effect the highest
  of what the running sequences give it (how far its step is up, times its value and the memory's fader).
  `SettleEffects` keeps that from every tick in `EffectRun.Played` and starts the effect's cycle when it
  rises from 0 while the fader does not run it already; a frame takes the higher of the fader and a fresh
  `AddSequenceEffects` of that moment (a memory held with SOLO DOWN gives nothing). The effect runs while
  either plays it (`EffectRun.Plays`): its key on the pages is lit, and `EffectPlayback.Played` says how much
  the sequences give. The key and the `toggle` of `SetEffectControl` still work the fader alone.
* **The pages** get the playback of each effect in `Playback.Effects` (on every round of `DeskClock` while
  something moves, about 30 times a second), and in `Playback.EffectLevels` the channels the effects change,
  at what the effects make of them before solo, the limits, the master and Black out. The page lays these
  over the faders it shows; the Stage view takes them for the lights. What the sequences give comes the same
  way, only the channels they light (`Playback.SequenceLevels`, a `ChannelLevels`); `Playback.Levels`, with
  every channel, stays in the desk program (`JsonIgnore`), and the page makes its own list of every channel
  from it (`DeskStore.sequenceLevels`). `PreviewEffect` gives one cycle in 48 frames (where the heads point, the level
  and color of every light or cell) for the preview of the Effects view, which shows it at no more than 2.5
  flashes a second. On the Stage view a change of a light in an effect shows at once and then stays at least
  167 ms (the time starts at a change, so that a short flash is never lost between two looks); while the
  effect flashes more than 3 times a second, once a second, with "⚡" and its real rate over it. A head with
  pan and tilt shows a beam there (`beamOf` in `stage-view.ts`): turned 90° + (pan - 0.5) × 540° (the middle
  of the pan faces the audience), 0.6 to 3 squares long by its tilt, in its color, dashed while it is dark.
  The plan knows neither how a head hangs nor its real ranges, so the beam is a sketch.
* **The page's parts:** `desk/effects.ts` (the types, in the first download), `desk/effect-shapes.ts` (the
  shapes, speeds and new effects, loaded only by the views that come later), `effect-tips.ts` (what each
  field of the editor is for, its tooltip), `effects-view`, `effect-editor` (the effect's own fields, the
  tabs of its layers and a card with the fields of the layer shown, in two columns of one width; the form it
  shares with the sound editor is `shared/editor-form.css`, named in the styleUrls of both),
  `effect-live` (under the preview), `effect-preview`, and `effect-section`, the row of effect faders that the
  Effects view and Main share. On Main it is deferred, so that the first download stays under its warning
  limit of 520 kB (`angular.json`).
* **Project file version 7:** `effects` (the lights and the group of each by their places in the plan's
  lists, like the steps), `effectIndependents`, and steps with `"target": "effect"`. Only a project with
  any of them says version 7; others stay version 5 or 6, which older desks read.
* **Project file version 15:** the effects of Effects 2 (`Effect.IsNewer`): a `blend`, the newer shapes,
  `width`, `height`, `rotation`, `swings`, `points`, `smooth`, `run`, `times`, `offset`, an `attribute` with its
  `range`, `layers` (each an effect without `number`, `name` and `speed`, with its `speedFactor`), and
  `follows`, `input`, `changes` and `depth`. Only a project with one says version 15.
* **Project file version 17:** a sound louder than its file: `"decibels"` over 0, up to
  `Sound.MaxLevelDecibels` (10). The volume of all sounds still stops at `Sound.MaxDecibels` (0). Only a project
  with one says version 17: an older desk would refuse the sound. The editor's slider of a sound's level goes as
  a Soundcraft Ui fader (`soundPlaceOf` and `soundDecibelsAt` in `sounds.ts`, the law of `UiFader`): 0 dB at
  place 195 of 255, +10 dB at 255. A track at +10 dB with the volume at 0 dB puts PLAYER L/R at the top.
* **Project file version 16:** a layer switched off (`"disabled": true` on a layer, or on an effect whose own
  layer is off, which `Effect.CheckedAs` keeps only while the effect has layers; `Effect.HasLayerOff`). A
  layer that is off is left out of the frame (`EffectFrameAt`) and of the inputs that are heard
  (`FollowedInputs`), and the page counts no flashes for it. Only a project with one says version 16: an older
  desk would play the layer.
* **Project file version 8:** sequences whose steps add (`"add": true`), release (`"target": "release"`,
  `"number"`: the step it takes down, counted from 1 in its sequence, no `releases`) or play an effect. A
  desk that reads versions 6 and 7 would play a step that adds as one that does not, or refuse the release
  with a message about the stack, so only such a project says version 8; the others stay as they were. A
  release a file names wrongly (itself, or a step the sequence does not have) takes down none.

### Effects from outside

For another program: the hub's `SetEffectControl(effect, control, value)` works one effect's playback, as
the page's keys and faders do. "Effect 3 speed = 120 BPM" is
`SetEffectControl(3, "speed", 120)`; over SignalR from a script,
`connection.invoke('SetEffectControl', 3, 'speed', 120)`.

| Control | Value |
|---|---|
| `go` | 1 brings the fader up to full in the fade-in time, which starts the effect; 0 down to 0 in the fade-out time, which stops it |
| `toggle` | Any: down when the effect runs and is not already on its way down, else up |
| `level` | Its fader, 0 to 100 per cent: from 0 it starts the effect, at 0 it stops it |
| `speed` | 0.5 to 600 BPM (cycles a minute) |
| `size`, `spread` | 0 to 100 per cent |
| `reset` | Any: the stored speed, size and spread again |

It returns the effect's playback after the change, and the pages hear of it (`EffectPlaybackChanged`). It
changes this run only, like the faders: no Undo, nothing saved, and it works while the stack is live. A
value out of its range is refused with the reason ("The speed of an effect goes from 0.5 to 600 BPM.").
The MIDI controllers call it through the targets `fader.effect.N`, `fader.effect-speed.N` and the like (see
[MIDI controllers](#midi-controllers)); OSC is to do the same.

### Sounds

The desk program plays the sounds itself, with NAudio (MIT): on Windows through WASAPI, shared, on one
device of the PC; elsewhere, and on a desk for tests (`--Sound:Output=none`), the mixer runs on a clock of
its own without a device, so that playing, ending and the positions work the same.

* **Where:** `Sound.cs` is a sound as the project keeps it (number 1 to 64, name, the file's name and hash, start, end, loop, its level in decibels, fades, pan, speed, pitch, echo, reverb)
  and its check. `Desk.Sounds.cs` plays them as the desk sees it: the faders, the keys with their fades, the
  volume of all sounds and MUTE; it tells `ISoundPlayer` what to start, level and stop. `SoundEngine.cs` is
  that player: the device (`sound.json` of the PC beside `midi.json`: the device's id, empty for Windows'
  default, the pair of outputs (`outputs`; the `music` of a sound.json of before is read as it), the
  device to listen on, and the mixer and its playlist; the page's Sound tab of Settings,
  `sound-output`, which shows the outputs only for a device of more than two), watched every 2
  seconds for a
  device that went or came back. A change of the outputs or of the listening leaves the device open.
  `SoundMixer.cs` mixes on the audio thread: commands are posted to it, gains move in short ramps, the
  sounds go out on their pair of outputs, under the volume of all sounds and MUTE; a voice's gain is
  its fader times the gain of its sound's own level (`Sound.GainOf`). `SoundVoice.cs` is one
  sound: the file read from its start to its end (in a loop), the speed (WdlResampler), the pitch
  (SmbPitchShifter, only when the pitch is not the speed's), pan, echo (a delay with feedback) and reverb
  (Freeverb).
* **Listen on:** the mixer writes what goes out, every sound in stereo under the
  master, into a `ListenTap` (`ListenTap.cs`), a ring of a second that the second device reads on its own
  clock (`ListenSource`: WdlResamplingSampleProvider to its rate, the first two of its outputs). Two devices
  never run at quite the same pace: the reader stays 80 ms behind, jumps on when it falls more than twice
  that behind, and waits (silence) when it catches up. The device of the sound itself is not opened again
  (state "same").
* **Decibels:** every level of a sound is in decibels, -100 (nothing) to 0, to a tenth (`Sound.Tenth`,
  never minus zero): a sound's own level (`Sound.Decibels`, "decibels" in the project file, left out at 0) and
  the volume of all sounds (`Desk.SetSoundVolume`, `DeskState.SoundDecibels`, not in the project). A gain
  is 10^(dB/20), nothing at -100. The fader of the volume of all sounds, on the page (`decibelsAt` and
  `placeOf` in `sounds.ts`, also the slider of a sound's level) and on a MIDI controller
  (`FaderScale`), has the gain as its place squared: 255 places, 0 dB at the top, -12 dB half way. A file
  written before this kept "volume" in per cent; it is read as 20·log10(p/100), at most 0 dB (120 % plays at
  0 dB, 0 % is nothing), and written as decibels from then on; its "category" (music or a sound effect,
  which had a color and outputs of its own) is passed over. Every new sound is at 0 dB, a track too; the
  volume of all sounds is -20 dB at first (`Desk.DefaultSoundDecibels`, the page's
  `DEFAULT_SOUND_DECIBELS`), and a double click on its fader puts it back there.
* **The wave:** `GET /api/sounds/{hash}/wave` reads the whole file once (`SoundWave.cs`, on a thread of
  the pool) and gives the loudest sample and the mean loudness of each of 1000 parts, 0 to 255, as Base64;
  the store keeps it while the desk program runs. The page (`sound-wave`) draws it on a canvas and moves the
  line on at the sound's speed between the positions the desk program sends about 30 times a second; the
  pointer over it shows the time of the file there (`hover`), and while the sound is paused (`paused` in
  its playback) the line stands.
* **Steps of sounds** (`Step.SoundTarget`, "sound"): in the stack they move the sound's fader like an effect
  step (`Fader.Sound` in `Desk.StackParts.cs`); in a sequence `AddSequenceSounds` gives `SoundRun.Played`, the
  higher of it and the fader counts. `Step.Continue` (sounds only) keeps a step on through steps without
  Add, in the stack (`OnAfter`) and in `SequenceTimeline` (also through the start of a round), until a
  release names it; in the stack a step whose sound has ended leaves (`LeaveEndedSounds`), Stack off stops
  them (`StopContinuingSounds`), and `OnAt` (Prev, going round) takes a step of a sound other than the
  target only while its sound plays. A step of a sound that starts plays the sound again when it is over:
  `Enter` in the stack, and in a sequence a new step or round seen in `_soundStepsSeen`. Such steps make a
  file version 9 too ("continue": true).
* **Prev and Next at once:** `StackPrevious` and `StackNext` end every move (`EndMoves`), enter the step
  with `atOnce` (moves of no time, no crossfade) and settle the sounds right away, so a sound of a step that
  goes stops at once. After Prev a wait does not take the stack on (`Holding`): a step played by mistake
  does not come again. Play keeps the steps' times.
* **Skipped steps** (`Step.Disabled`, "disabled": true, version 9): the stack's `EntryBeside` passes over
  them (Play, Next, Prev, waits, going live from the first one not skipped; all skipped refuses going
  live), `OnAt` leaves them out; `SequenceTimeline.InTurn` makes the rounds of the other steps only.
  `SetStackStepDisabled` and `SetSequenceStepDisabled` work while the stack is live (so do `SetStackStepAt`,
  `SetStackStepMuted` and how a sound sounds, see below); they refuse the step that is on (the current one of the stack, the step a
  running sequence plays). The page sends them from the box at the end of a row, also while live.
* **Cues at moments of sounds** (`Step.At`, a `SoundTime(Sound, Seconds)`, in the file `"at": { "sound",
  "seconds" }`, version 10; only a cue of the stack has one, a step of a sequence with one is refused):
  `Desk.StackTimes.cs`. `FollowSoundTimes` runs in `Tick` after `SettleSounds`, so the positions are those
  of now. While the stack is live and not paused, the next cue goes on when its sound plays
  (`SoundRun.Voice`) at or past its moment; past several at once the stack goes straight to the last of
  them (`GoTo` at once; `EntryAfter` never goes round). A sound whose position goes back by more than
  `JumpBack` (0.25 s) from one round to the next (`_heard`) was sent back: the stack goes to the cue of the
  moment it is at now (`CueOfMoment`), unless the cue that is on belongs to that moment already
  (`BelongsTo`: it comes after it without a moment of its own). GO or Next ahead of the music sends
  nothing back. (Until 2026-11-26, afternoon, a sound merely behind the moment of the cue that is on
  counted as sent back, so a GO ahead of the music was undone at the next round.)
  `AdvanceStack` lets no wait take the stack on to a cue with a moment. `SetStackStepAt` works while the
  stack is live. Learn (`SetStackLearning`): `StackPlay` goes on also during a fade or a wait, and
  `LearnMoment` stores the position of the sound that started last (`SoundRun.StartOrder`, a counter: two
  sounds can start in the same tick) into the cue it went to, as one step of the history; Stack off ends
  Learn. The page: the At column with `CueMomentDialog`, the key Learn (`stack.learn` for shortcuts and
  MIDI), the moments in the cards and on the cue sheet, and marks on the wave (`SoundWaveStrip.marks`).
* **Pause and the sounds of the stack:** `StackPause` holds, besides the moves and the wait, the sounds of
  the cues that are on and of those on their way down (`StackSoundsThatPlay`) with `ISoundPlayer.Pause`,
  marked `SoundRun.Paused`; `ResumeSounds` lets them go on at the end of `Resume` (Play, Next, Prev) and in
  `StopStack`, and a start or a stop of the sound ends the pause too. Sounds of the hand and of sequences
  play on. `SoundMixer` takes a paused voice to silence within one read and then skips it, so it holds its
  place; `UiTrackPlayer` sends MEDIA_PAUSE and MEDIA_PLAY, once each (`_held`; not yet tried on the
  owner's mixer).
* **Muted cues** (`Step.Muted`, "muted": true, version 11): only a cue of the stack that plays a sound; a
  muted step of a sequence is refused (`AsSequenceStep`, and in a file). The sound plays unheard:
  `MarkUnheardSounds` (in `Enter`, after `LeaveEndedSounds` and in `SetStackStepMuted`) sets
  `SoundRun.Unheard` from the cue that holds the sound (`HoldersOf`), and `SettleSound` sends level 0 while
  it is set; a stop or the end of the sound clears it, and a sound no cue holds keeps it on its way down.
  Stack off stops every sound that plays unheard (`StopUnheardSounds`, beside `StopContinuingSounds`): with
  no cue left to make it heard, a hand on its fader would move a silent sound. `SetStackStepMuted` works
  while the stack is live; the page sends it from the Mute box of a row.
* **How a sound sounds, while the stack is live:** `SetSound` takes a change then when only `Decibels`,
  `Pan`, `Speed`, `Pitch`, `Echo`, `EchoTime`, `EchoRepeats`, `Reverb` and `Room` change
  (`OnlySoundOfItChanges`); anything else needs the stack off. The editor of the page leaves those open
  while live (`LIVE_KEYS`).
* **The editor** sends a sound at once and then at most every 60 ms while it keeps changing (a slider), the
  newest each time; the history makes one step of them. A list of the sounds that comes meanwhile leaves the
  sound being sent as the page has it.
* **Files:** `SoundStore.cs` keeps each file once, under the start of its SHA-256 (32 hex digits), in
  `sounds` beside the LAN password (`--Sound:Folder`). A page sends a file with `POST /api/sounds?name=`
  (SignalR would take 10 MB at most), and `GET /api/sounds/{hash}` gives it back. Save writes the project's
  files into "<Name> sounds" beside "<Name>.json"; Load copies those the store lacks. A project with sounds
  is a file of version 9. Export takes its files into the ZIP (in `sounds/`, see Export, Import and backups),
  and Import of a ZIP takes them into the store. An example with sounds has them in "<Name> sounds" beside it too: `examples/8
  Playing sounds sounds`, made from noise, filters and sine waves by `backend/ExampleSounds` (`dotnet run
  --project backend/ExampleSounds -- <folder>`, on Windows, whose own encoder makes the MP3 files; no part
  of the solution). It gives the same files byte for byte (one random generator for all, in a fixed order:
  a new sound goes last, so the others stay as they are); the loops are WAV, so that they go round
  without a gap, the rest MP3. "Puppet dance" of example 10 (120 BPM, a bar every 2 seconds) has its
  sections at 0:08, 0:16, 0:24 and 0:28, claps at 0:26 and 0:27 and a last chord at 0:36: its cues come there.
  The Load window lists the examples by the numbers they start with (`ProjectStore.Examples`: 10 after 9). DmxBox.Server copies them with the examples, Lumenet.exe carries
  them as resources and unpacks them into the examples' folder, and opening the example takes them in.
* **The hub:** GetSounds, SetSound (the file must be in the store, a track needs none; a file name another
  sound uses for another file gets "(2)"), DeleteSound, CopySound, SetSoundControl ("go", "toggle", "level"
  in per cent: also the way in for MIDI; "pause" 1 or 0 and "stop", Play, Pause and Stop of the Sounds view: a
  pause of the hand is `SoundRun.HandPaused`, apart from the stack's `Paused`, so that GO does not let it go
  on, and it is kept in the show state; "stop" puts the fader to zero at once and the place back to the
  start), SeekSound, SetSoundVolume (decibels, -100 to 0), SetSoundMute,
  SetSoundListen (LISTEN, from any page), SetSoundIndependent, GetSoundOutput and SetSoundOutput (only a
  page on the PC), GetMixerPlaylists, GetMixerTracks and AddMixerTracks (any page: the tracks of a playlist
  that are no sound yet become sounds in the free numbers, one step of Undo). The pages hear SoundsChanged,
  SoundPlaybackChanged, SoundMasterChanged (decibels and MUTE), SoundOutputChanged (the pages on the PC),
  MixerChanged and SoundListenChanged (all; Hello has `mixer` and `listen` too).
* **Tracks of a Soundcraft Ui mixer:** a sound with a `Playlist` is a track of the mixer's USB stick, and
  plays on the mixer's player while the mixer answers; every other sound is a file and plays on the PC,
  side by side (no mode switches between them; at first there was a "player mode" in which only tracks
  played, and the owner found that it only got in the way). `UiMixer.cs` is the link, worked out from soundcraft-ui-connection
  (MIT, Ferdinand Malcher): a websocket to ws://address, frames "3:::" with lines "SETD^path^number" and
  "SETS^path^text"; the mixer sends its whole state on connecting, every change after that but not the
  client's own (so the link notes what it sets), and its meters about 50 times a second: 5 seconds of
  nothing is a lost mixer (a Wi-Fi gone). ALIVE every second, a new try every 2 seconds, the lines out
  one after the other through a channel. Lists on request: MEDIA_GET_PLISTS gives PLISTS^..., and
  MEDIA_GET_PLIST_TRACKS^list gives PLIST_TRACKS^list^... (empty entries dropped; names sent back
  exactly, a stick keeps many in NFD). The player: settings.playMode 0 (manual), MEDIA_SWITCH_TRACK^list^track,
  MEDIA_PLAY, MEDIA_STOP; var.currentState (2 playing, 3 paused), var.currentTrack, var.currentLength,
  var.currentTrackPos (0 to 1); MEDIA_JUMP_TO^part (0 to 1) jumps, as the mixer's own web page does. Of
  the mixer's channels the desk works PLAYER L/R only (p.0 and p.1, the same value; `UiFader` is the
  mixer's fader law: 0 dB at 0.7647, +10 dB at the top), while it answers, as the sound section, both
  ways. The desk sends the volume of all sounds while no track plays, and while one does the volume plus
  the track's own level plus 20·log10 of its fader (`UiTrackPlayer.TargetDecibels`), from the bottom at
  the start of a track, at most every 50 ms while it moves (the last place after that pause, on a timer),
  the bottom at once; MUTE sets p.0.mute and p.1.mute. A track the desk stops takes PLAYER L/R to the
  bottom before MEDIA_STOP, and they stay there (`StopQuietly`, `Wake`): the player sounds on a moment
  after MEDIA_STOP, and with PLAYER back up at once the owner heard up to half a second at full level. The
  quiet lasts `QuietTime` (1.5 s), longer while the mixer says the stopped track plays (at most 4 s); a
  track started meanwhile gets its level when the mixer says it plays that one. The other way: the mixer tells no client its own
  changes, so every p.0/p.1 mix or mute `UiMixer` hears is another's (`PlayerMoved`, `PlayerMuted`),
  except what it tells in the first 1.5 s after it was found again when the link had set PLAYER before:
  that is its state as it was, and the desk sends what it wants instead. `UiTrackPlayer` turns a heard
  place into the volume of all sounds (what is left after the level and the fader of the track that plays;
  nothing while its fader is at 0) and a heard mute into MUTE, and records the place as sent, so that
  nothing goes back; `VolumeHeard` and `MuteHeard` go through the engine (`ISoundPlayer`) to
  `Desk.SoundMasterHeard`, and Program.cs tells every page (SoundMasterChanged; MIDI motors follow the
  desk). The first connection takes PLAYER as it stands. (At first the desk set 0 dB,
  far too loud in the room; then the level on the mixer was 100 % and the desk's volume worked from it;
  then each track got a level of its own in decibels; then the owner made PLAYER L/R the sound section,
  both ways, the volume at -20 dB at first.) `UiTrackPlayer.cs` plays tracks (sounds with `Playlist`,
  `Sound.CheckedTrack` keeps only name, level and fades; `SameSource` compares tracks): one at a time,
  counted as playing for 3 seconds after its start whatever the mixer says
  (the player loads), then while the player has it (`SameTrack`: NFC, a folder before it, no ending); a
  track the player never took is missing; while the link is lost a track plays on. `SoundEngine` routes by
  `_onMixer` (the sound under a number is a track); a track without the mixer is missing at once.
  sound.json keeps `mixer` and `playlist` (empty: every track, "~all~"); a `playerMode` of before is
  passed over. The key Find of Settings (`FindMixers` of the hub, only from the PC; `UiMixerFinder.cs`)
  tries port 80 of every address of the PC's networks (254 of each, those of the 24 bits around the PC in a
  bigger one) and 10.10.1.1, within 0.7 s, then asks those that answer as the link asks a mixer: one that
  tells its model is one. It changes nothing on them. Checked against a Ui16 (firmware 1.0.7548): its lists, and with the owner's word one
  track played with PLAYER L/R both ways (see the checks, 2026-11-25, evening); the tests use a pretend mixer
  (`PretendUiMixer.cs`).
* **MIDI:** fader.sound.N moves a sound's fader, fader.sound-volume the volume of all sounds (-100 dB at 0,
  0 dB at the top, the gain as the place squared).
* **Seeking** (`SeekSound` of the hub, `ISoundPlayer.Seek`): a file's voice jumps on the mixer's thread
  (`SoundMixer.Seek`, clamped to its start and a moment before its end, its gain from 0 again so that it
  does not click); a track jumps with MEDIA_JUMP_TO once the mixer told its length. The page sends it from a
  double click on the wave (`sound-wave`, a slider for the keyboard while the sound plays), also from the
  wave over the Stack and Stage views (`sound-now`, the sound `DeskStore.shownSound` picks).
* **The end of a sound** (`Desk.Sounds`): where its fader is the hand's (`FaderOfHand`: no sequence plays
  it, the live stack neither moves it nor has a step of it on), a sound without a loop takes its fader down
  with its end: `FadeAtEnd` starts a move to zero in the time that is left once that is no more than the
  fade-out time (not while a key moves the fader), and a sound that is over drops its fader to zero.
  `EndFading` marks that move: a seek takes it back. Faders the stack holds keep the old way (over with
  the fader up), on which Continue and the restart of a step rely.
* **Sound keys of the independents** (`Desk.SoundIndependentCount`, 32 bound to sounds 1 to 32): kept in
  the project ("soundIndependents", written only when not as on a new desk, version 9), set with
  `SetSoundIndependent`, heard as SoundIndependentChanged; on the page `ind.sound.N`, a count in Settings.

### MIDI controllers

The desk program takes the MIDI controllers of the PC, not the page: several pages are often open at once
(Stage on a second screen, phones) and each would hear every message, Web MIDI works only in Chrome and Edge
and only on localhost or HTTPS, and a controller belongs to the PC it is plugged into.

* **Library:** [DryWetMIDI](https://github.com/melanchall/drywetmidi) 8 (`Melanchall.DryWetMidi`, MIT, kept
  up to date). It reads and sends MIDI on Windows and macOS through a small native library of its own,
  without a driver, and lists the devices by their names. Linux has no devices for it; the simulators work
  everywhere. It stays behind the desk's own `IMidiPorts` (`MidiPorts.cs`): `DryWetMidiPorts` lists and
  opens the devices of the PC (looked for every 2 seconds), `SimulatedMidiPorts` those of sim.cmd, and
  `CombinedMidiPorts` both, so another library could take its place there. Lumenet.exe carries the native
  library for 64-bit Windows inside and unpacks it when it starts (`IncludeNativeLibrariesForSelfExtract`);
  those for 32-bit Windows and macOS are left out (`LeaveOutOtherMidiLibraries` in `Lumenet.csproj`).
* **Where:** `MidiControl` (a hosted service) opens the devices that are used, opens again by its name one
  that was pulled out and is back, learns, keeps the last 40 incoming messages for the pages that show them,
  and every 50 ms sends what goes back. `MidiMapper` turns a message into a key press or a fader move,
  `MidiDeskFaders` moves the desk's faders (`IMidiDesk`), `MidiFeedback` makes the lights and values that go
  back, `MidiSetup.cs` holds the setup, its check and `midi.json`, `MidiPresets.cs` the ready-made mappings,
  and `ControlTarget.cs` the names of the targets and the scales of the faders.
* **DMX IN of the boxes:** `DmxInPorts` puts the DMX IN of every box that answers and has one among the
  devices, "DMX IN (switch 3)" for the number set on its switch, an input only. Opened, its box link asks the
  box what came in, in every round of its own (`GetInput`, 40 a second), and every channel that changed comes as
  a message of the kind `Dmx` (the channel 1 to 512 as its number, the level as its value); the first frame only
  says where the console stands.
  A mapping `"message": "dmx"` takes a channel 1 to 512 on MIDI channel 1: a fader takes its level as it is,
  a key is pressed from 128 on; nothing goes back (no feedback).
* **Keys go through a page:** the desk program does not press the desk's keys itself. It sends a key
  (`MidiKey`) to the page on the PC that was used last (`ClaimMidi` when it connects, gets the focus, a click
  or a key; at most once a second), which presses it as its shortcut would (`Keyboard.midiKey`): the locks,
  the Record keys and the holds of a solo are the page's own. That page tells which pages of faders it shows
  (`ReportMidiPages`, for the slots) and how the keys the controllers have are lit (`ReportMidiLamps`, only
  what changed, at most every 40 ms; `desk/action-lamps.ts` works a lamp out from the store, also for a key
  that is not shown). Without such a page the keys do nothing; the faders still work. A phone never claims.
* **Faders** go straight to the desk (`SetChannel`, `SetMemoryLevel`, `SetMaster`, `SetRate`, the speed of a
  sequence as a step of Undo, `SetEffectControl`), and the pages hear of them as of any change.
* **The names of the targets**, which OSC is to use too: a key by its name in `desk-actions.ts`
  ("memory.5", "stack.play", "page.channel.next"), a key of the pages shown "slot.channel.3", and the faders:

  | Name | Fader | Its 0 to 255 |
  |---|---|---|
  | `fader.channel.N` | channel N, 1 to 8192 | its level |
  | `fader.memory.N` | memory N, 1 to 512 | its level |
  | `fader.master` | the master | its level |
  | `fader.rate` | Rate | 30 to 300 BPM |
  | `fader.sequence.N` | the speed of the sequence in memory N | 0.1× to 1× in the lower half, 1× to 10× in the upper, 1× at 127 and 128 |
  | `fader.effect.N` | the fader of effect N, 1 to 512 | 0 to 100 % |
  | `fader.effect-speed.N` | its live speed | 0.5 to 600 BPM, by octaves |
  | `fader.effect-size.N`, `fader.effect-spread.N` | its live size and spread | 0 to 100 % |
  | `fader.slot.channel.K`, `fader.slot.memory.K`, `fader.slot.effect.K` | the Kth fader of the page shown | as above |
  | `fader.console.N.P` | fader P of the console's control N (a knob: 1; a pad: 1 pan, 2 tilt) | as the fader it moves; a group or a light its intensity, a pad 0 to 1 across |

* **Messages:** Note On and Off, Control Change (absolute; a pair N and N + 32 for 14 bits, the coarse one
  clearing the fine half; relative in three kinds: 1 up and 127 down, 65 up and 63 down, 1 up and 65 down,
  2 of 255 a click), Pitch Bend (14 bits) and Program Change (a press let go at once), each on a device and a
  channel. Running status is kept; SysEx and real-time bytes are passed over. **Pickup:** a fader takes over
  once its control comes within 3 of 255 of the desk's value or passes it; a move of the desk's fader from
  elsewhere makes it wait again. **Feedback:** a light goes only when it changed (on a channel and a note
  that may be others than the key's own, `MidiLights`); a value not while the hand moved its control in the
  last 0.4 s; a control that was pressed or moved gets its light or value again after it (a controller that
  lights its own key while it is held, a motor the desk did not follow). A light without a blink of its own
  is blinked by the desk, twice a second.
* **midi.json** beside the LAN password: `{ "format": "lumenet-midi", "version": 1, "devices": [...],
  "mappings": [...] }`, a mapping `{ "device", "channel", "message": "note|cc|cc14|pitchbend|program|dmx",
  "number", "target", "mode", "pickup", "feedback", "lights" }`. A file that cannot be read is kept as
  `midi.json.bad`, and the desk starts without one. A file of the builds that had the sound inputs among the
  devices (never released) is read without them: devices "Sound IN: ..." and mappings "beat" and "tempo".
  Export puts the devices and mappings into its file as `midi`.
* **The hub:** `GetMidi`, `SetMidiDevice`, `SetMidiMappings`, `LearnMidi`, `UseMidiPreset`, `GetMidiSetup`,
  `SetMidiSetup` and `WatchMidi` only from the PC, `ClaimMidi`, `ReportMidiLamps`, `ReportMidiFaders` and
  `ReportMidiPages`; to the pages `MidiChanged`, `MidiMessages`, `MidiKey`, `MidiFader` and `MidiRole`.
* **The page:** `desk/midi.ts` (the types), `desk/desk-midi.ts` (the state, the keys it presses, the lamps and
  pages it tells), `desk/action-lamps.ts`, `desk/midi-targets.ts` (the list of the MIDI tab, loaded only with
  it), and the components `midi-view` (the MIDI tab of Settings, `/settings#midi`; a view of its own, `/midi`,
  until 2026-11-28, and that address opens the tab now), `midi-devices`, `midi-monitor` and `midi-targets`.
  **Listen** of the MIDI tab is the Keyboard tab's (`Keyboard.listen('midi')`): its
  pick goes to `Keyboard.midiPicked`, which the list shows (marked, the focus on Learn) and nothing more.
  Listening for MIDI a fader can be picked too: a fader of the desk says its target as `data-fader`
  ("fader.channel.12", on the strips, the master, the rate, the speed of a sequence, the live faders of an
  effect and the faders of a light), and a press on it is held back like a press on a key, so it does not
  move; the double click of a pick is passed over (the rate fader's own goes back to 120 BPM).
* **The ready-made mappings** follow the manuals of the APC mini mk2 (pads: Note On with a color of its palette
  as the velocity and the brightness as the channel, 1 for 10 %, 3 for 50 %, 7 for full) and the
  nanoKONTROL2 (CC mode; its LEDs answer only in the LED mode External). Behringer's manuals do not say how
  the X-Touch Mini and Compact light their keys in Standard mode: as darktable sends it, the Mini by Note 0
  to 15 on channel 1 (8 below the key's own; 0 off, 1 on, 2 blinking), the Compact by the note 16 below the
  key's own on channel 2 with 2 for on. A knob of either is set, with its ring, by its own controller.

### OSC

OSC from other programs (`backend/DmxBox.Server/Osc`) works the same targets as MIDI, by their names:

* **`OscMessage.cs`** reads the packets of OSC 1.0 (`OscPacket.Read`): a message, or a bundle of messages
  and bundles (their time tags are not waited for), with the arguments i, h, f, d, s, S, c, b, t, r, m, T, F,
  N, I and arrays; a whole number comes out as a long, a float as a double. Read leniently: what is no OSC
  gives nothing, a message with a kind of argument it does not know is passed over, a sender without type
  tags or without the last zeros is understood. `OscPacket.Write` and `Bundle` make packets, for the tests.
* **`OscInput.cs`** turns a message into a key or fader: the address after `/lumenet` (which may be left
  out), slashes for dots, is a `ControlTarget` name. A key: no argument (an impulse, nil, a text) presses it
  and lets it go, above 0 or true presses it, 0 or false lets it go (held keys are kept, `LetGo` lets them
  go when OSC goes off). A fader: a double 0 to 1 or a long 0 to 255, at once, without pickup. The keys go
  through `MidiControl.PressKey`, so the page on the PC used last presses them; `MidiControl.HandleOsc` does
  it under the MIDI lock and lists the message as from "OSC from <address>". A name like a key's that the
  page does not have goes to it all the same (the page passes it over, and its list says "The desk has no
  key").
* **`OscControl.cs`** (a hosted service) holds the UDP port while OSC is on (exclusively, so that no other
  program shares it), with `osc.json` beside `midi.json` (`OscSetupFile`, off and port 8000 at first). A
  message of this PC (`LanAccess.IsLocal`) always counts, one of another device only while LAN is on; the
  others are listed as refused. `MidiState.Osc` (`OscView`: on, port, off/listening/failed, the problem)
  goes to the pages with the MIDI; the hub's `SetOsc(on, port)` works only on the PC. `--Osc:Bind=127.0.0.1`
  keeps a test desk on the loopback (the tests' server has it).
* **The page:** `osc-panel` on the MIDI tab of Settings (the switch, the port, what it does, where to send), the
  addresses in `midi-targets` while OSC listens (`oscAddress`), and `isKnownTarget` for the list.
* Nothing goes back over OSC yet (no feedback to TouchOSC).
* Windows may hold the first packet of a new flow (a sender and this port) back for a moment while its
  firewall looks at it, and drop what comes meanwhile; after that everything arrives. The tests keep one
  sender for the whole test: a sender closed right after its send can lose its packet altogether.

### Timecode

A timecode from outside runs cues of the stack (`backend/DmxBox.Server/Timecode`):

* **As a sound:** a cue's moment is `SoundTime(SoundTime.Timecode, LabelSeconds)`, sound number 0. The label
  seconds are h × 3600 + m × 60 + s + frames / 100: they keep the order at any frame rate and give the frame
  back exactly (`TimecodeValue`). In the file `"at": { "timecode": "hh:mm:ss:ff" }` (version 14).
  `FollowSoundTimes` (`Desk.StackTimes.cs`) starts at sound 0 and `PositionOf(0)` is the running timecode's
  label seconds, so following, jumps (forward past several cues, back by more than `JumpBack`), waiting and
  Learn (`LearnMoment` takes the timecode before a sound) work as for a sound. `Desk.SetTimecode(time, rate)`
  takes each time (`Desk.Timecode.cs`); `RunningTimecode` is the last one while it is younger than
  `TimecodeLasts` (1 s), and `Playback.Timecode` ("01:02:03:04 (25)", left out when none) shows it on the
  pages with the playback, about 30 times a second.
* **`TimecodeInput.cs`** (a hosted service): the source in `timecode.json` beside `midi.json`
  (`TimecodeSetupFile`: off, midi or artnet; off at first). MIDI: `MidiControl` forwards the quarter frames
  (F1) and the full frames (SysEx F0 7F dev 01 01 hr mn sc fr F7) of the devices it uses, before its lock;
  `MtcDecoder` puts 8 quarter frames together and adds 2 frames, as the time they carry is two frames old
  when the last arrives. Art-Net: ArtTimeCode (OpCode 0x9700, `ArtNetTimecode` in the library) on UDP 6454,
  bound with SO_REUSEADDR so that other Art-Net programs share the port, and taken from any sender: choosing
  it on the PC is the permission, and nothing but cues with a time can be reached through it.
  `MidiState.Timecode` (`TimecodeView`: the source, off, listening or failed, the problem and the port) goes
  to the pages with the MIDI; the hub's `SetTimecode(source)` works only on the PC.
  `--Timecode:Bind=127.0.0.1 --Timecode:ArtNetPort=6455` keep a test desk off the real port.
* **The page:** `timecode-panel` on the MIDI tab (the source, the state with the port, the time that comes
  in), Timecode as the first choice of the cue's moment window (`cue-moment-dialog`; `parseTimecode` and
  `timecodeText` in `moments.ts`), and the time in the Stack view's line.
* **Not yet:** LTC (see [Ideas for later](#7-ideas-for-later)), and a timecode sent out.
* On Windows a datagram on the loopback sent with a synchronous `UdpClient.Send` to a receive that waits
  asynchronously can be lost, and so can one whose sender is closed right after it: the test sends with
  `SendAsync` and keeps its sender until the time has arrived.

### RDM

The RDM tab of Settings (`frontend/src/app/rdm/`) reads and changes the lights with RDM on the lines of the
boxes through `RdmService` (`backend/DmxBox.Server/Rdm/`). The service talks to each box with a `DmxBoxClient`
of its own, so RDM never waits behind the levels the box link sends, nor they behind it; it only talks to
boxes the desk knows (a page cannot make it send to another address), off the hub's thread.

* **Hub:** `GetRdmBoxes` (each box that answers: its number, whether it does RDM, still searching, the IDs of
  its lights), `GetRdmLight` (one light, read from the light: DEVICE_INFO, the maker, model and name, Identify,
  and the names and channels of its modes, at most 32), `SetRdmLight` (name, address, mode, Identify; the mode
  before the address, then the light read again) and `SearchRdm`.
* **Requests:** asked again once when the answer came spoiled or the box was busy with another program's RDM,
  and after the wait a light asks for (ACK_TIMER, at most a second). A refusal (NACK) is said in words ("the
  value is out of its range"). Names go to the lights as plain ASCII, at most 32 characters: accents are
  dropped (RDM's texts are ASCII).
* **The page** reads the lights one after the other, so a box answers each between its DMX frames and the
  table fills in as they come; it asks again every 600 ms while a box searches, says where two lights take the
  same channels, and switches Identify off for the lights it lit when the tab is left.

### The way back into a show

What happens when the desk program stops in a show (`backend/DmxBox.Server/Recovery`, `Guard`), at the
owner's wish of 2026-11-30. Every file lives beside the autosave file (`ProjectStore.OwnFiles` keeps them out
of the project list where a test desk shares one folder).

* **The start** (`StartOptions`, `start-options.json`, only the PC sets them): `OpenLastProject` (true at
  first: `ProjectStore` notes the file or example of every project saved or opened in `last-project.json`,
  and `OpenLast` opens it when the autosave brought nothing back), `AfterCrash` (`ask`, `continue`, `clean`)
  and `SoundFade` (seconds, 1 at first; -1 leaves the sounds off).
* **The live state** (`Desk.ShowState.cs`, `Core/ShowState.cs`): `TakeShowState` copies what runs (the faders,
  master, blackout, rate, the claims of the attributes, the sequences' starts and seeds, the effect runs, the
  sound runs, the stack with its cues by number, its phase, pause, moves and crossfade, the console's clocks
  and beat buttons) with the desk seconds they had; null while nothing runs. `RestoreShowState` puts it on a
  desk with the same project and moves every time on by the gap (`now - state.Now`), so the show goes on from
  where it stood: a fade that ran finishes, effects and sequences keep their phase. A sound that played gets
  `SoundRun.StartAt` (and `StartPaused` under a paused stack): `SettleSound` seeks it there as it starts; its
  fader comes in over `SoundFade`.
* **`ShowRecovery`** keeps it in `show-state.json` (`ShowKeeper` every 200 ms: at once after
  `Desk.StackChanges` moved, at least every second while something runs; taken away when nothing runs, and at a
  clean stop). `Begin` at the start (after the autosave and the last project) reads it: `clean` deletes it;
  `ask` holds the output (`Desk.HoldOutput`) and offers it (`RecoveryView`, the hub's `GetRecovery`,
  `ContinueShow`, `StartClean`, `RecoveryChanged`, after which the pages take the whole desk again);
  `continue` holds it 3 s for the boxes to be found, then continues by itself. `Continue` opens the show's
  project when another one is open, restores, and lets go (`ReleaseOutput`): with a light-only fade in of 2 s
  (`ComeBack` in `GetOutput`) when a box's uptime is shorter than the time since the state was kept (it went
  dark). Nothing is written while a show waits.
* **The output held**: `BoxLink` pings but pushes nothing (`_pushHeld` pushes everything once let go),
  `NetworkOutputs` and `OpenDmxLink` send nothing, `UsbLink` opens the port but asks nothing (the serial
  number question stops an Enttec Pro's DMX) until it is let go.
* **Go to cue** (`Desk.StackGoTo`, the hub's `StackGoTo`): `OnAt(target, everySound: true)` keeps the cues of
  sounds that play on even when their sound does not play; `PlaceSoundsAt` gives those a `StartAt`: the place
  `NoteCuePlaces` noted when the stack last came to that cue, else the cue's own `At` of that sound. The
  places are kept per project name in `cue-places.json` (`CuePlaces`, following `ProjectStore.Opened`).
* **The guard** (`DeskGuard`, `GuardWatch`): the same program file started with `--guard` (Lumenet.exe starts
  it after the desk; the Pi's service with `--Guard:On=true`, a test desk also with `--Guard:RestartsDesk=true`).
  It holds the desk's process handle from the start (or its exit code cannot be read later), asks
  `/api/alive` every second (200 while the desk's lock can be had and `DeskClock.Ticking`; nothing while it
  is stuck), and after 3 s of silence counts down 7 s (Keep waiting +10 s, Restart now at once) and kills it.
  A desk that ended with an exit code other than 0 is started again with `--Tray:OpenPage=false`, at most 3
  times within 2 minutes (`guard-restarts.json`) unless Restart now asked for it; on the Pi systemd does that.
  Its small server on 127.0.0.1 (`/guard`, `/guard/wait`, `/guard/restart`) answers the pages of this PC
  (Access-Control-Allow-Origin for loopback origins only); its keys need the token `/api/alive` gives the
  desk's own pages (`GuardInfo`). It writes what it did to `guard.log`.
* **The page**: `DeskAlive` asks `/api/alive` every second (`ALIVE_FETCH` for the tests) and, after 3 s
  without an answer while connected, the guard; `NotAnswering` shows the countdown and its keys, the offline
  window says when the guard starts the desk again; `RecoveryDialog` asks on every page (Esc does not close
  it); Settings, General, Start; the Go column of the Stack view and the double click on the wheel.

### Lumenet.exe and its releases

`publish.cmd` (with `publish.mjs`) builds the page and then publishes `backend/Lumenet` as one self-contained
file, `publish\Lumenet.exe` (about 60 MB, .NET included):

```powershell
publish.cmd        # builds the page, then publish\Lumenet.exe
```

* `backend/Lumenet` holds the tray, the log window, and the sources of `DmxBox.Server` compiled in as well (a
  program cannot be put into another one's single file), with its packages (System.IO.Ports, DryWetMIDI,
  whose native library goes into the exe too). The page and the examples are resources of the exe;
  `make-icon.ps1` there draws its icon (three faders with knobs in the colors of the keys), which is the
  page's icon too.
* The version is 0.1 and the number of commits (`backend/Version.props` has the 0.1); the page shows it in
  the top bar.
* `.github/workflows/release.yml` runs after every push to `main`: the tests of the page, the box simulator
  built with `firmware\sim\build.cmd` (GitHub's Windows machines have Visual Studio's C compiler) and the tests of the
  desk program, then `publish.mjs`, then a release on the [Releases](../../releases) page with `Lumenet.exe` as its
  only file, named `v0.1.<number of commits>`, whose notes are the messages of the commits since the release
  before (`.github/release-notes.mjs`; the first release, those since the workflow came). A commit whose text
  has the line `Release-Notes: none` is left out of them (the commits of `ESHOP-PLAN.md`, the plan of the
  website and its shop). When a test fails, there is no release. The build there writes the repository into the exe, for its updates (see Updates).

### Lumenet for Linux

`node publish.mjs --linux arm64,x64` (`--page <folder>` takes a page built before instead of building one) makes
`publish/lumenet-linux-arm64.tar.gz` and `lumenet-linux-x64.tar.gz`: `backend/DmxBox.Server` published
self-contained as one file, renamed `lumenet` (`InvariantGlobalization`, so no ICU is needed; native libraries
extracted to `~/.net` at the first start), the page as `wwwroot`, the examples, and from `linux/` `install.sh`,
the systemd units `lumenet.service` and `lumenet-screen.service` and a README, with Unix line endings
(`.gitattributes`) and `arch` and `version` files. `publish.mjs` writes the tar itself (`tarOf`), so `lumenet` and
`install.sh` are executable also when it runs on Windows. The release workflow's job `linux` (ubuntu-latest,
after the release) builds the box simulator with `make`, installs ALSA, runs `dotnet test backend/DmxBox.Tests`
(the solution has the Windows-only `backend/Lumenet`), and adds both archives to the release; GITHUB_REPOSITORY
goes in as `LumenetRepository`, an `AssemblyMetadata` that `Program.StampedRepository` reads for the updates (only
when publishing, so the tests on GitHub see no repository). Without a way to replace itself the About tab says
`AppUpdate.OnLinux`: the install command brings the new version.

* **The service:** `install.sh` (POSIX sh, root) checks the processor (`arch`), installs what is missing with
  apt (OpenSSL 3, ca-certificates, ALSA; `libssl3t64`/`libasound2t64` on Debian 13 and Ubuntu 24.04), makes the
  system user `lumenet` (home /var/lib/lumenet, groups audio and dialout), copies the folder to /opt/lumenet,
  and enables `lumenet.service` (`--Lan:OnAtStart=true`, NoNewPrivileges, PrivateTmp, ProtectSystem=full). It
  waits for /api/health (curl or wget) and prints the addresses (`hostname -I`, without the cables of the boxes)
  and the first line of `~lumenet/.local/share/Lumenet/lan-password.txt`. `--remove` disables the units and
  removes /opt/lumenet, leaving the data. The folders of the user are asked with `SpecialFolderOption.DoNotVerify`:
  a new user has no `~/.local/share`, and .NET gave an empty path for it (the files went beside the program).
* **The screen:** `--screen` installs Chromium (`chromium-browser` on Raspberry Pi OS, `chromium` on Debian) and,
  without a desktop, cage and the user `lumenet-screen` (video, render, input, audio) with `lumenet-screen.service`:
  cage -s on tty1 (PAMName=login, Conflicts=getty@tty1), the browser through `/usr/lib/lumenet-screen/browser`, in
  kiosk mode at http://localhost:5080, so its page is on the computer itself; `ExecCondition` skips it without a
  connected screen (/sys/class/drm). With a desktop (display-manager enabled) an XDG autostart entry opens it.
* **Sound:** `ISoundDevices` is what the engine asks of the system: `WindowsSoundDevices` (WASAPI) or
  `AlsaSoundDevices` (libasound.so.2 through `AlsaPcm`: float32 interleaved, plug layer, not blocking,
  `snd_pcm_wait` 100 ms so that a thread stops quickly; an underrun is recovered, anything else fails the device,
  which the engine opens again). The devices come from /proc/asound (`AlsaDevices`: `sysdefault:CARD=id` for a
  card's first device, so the Pi's HDMI gets its IEC958 setup, `plughw:CARD=id,DEV=n` for others); "" is ALSA's
  `default`. `AlsaSoundOutput` plays 10 ms at a time at 48 kHz in stereo. MP3 on Linux: `Mp3Reader`, NLayer 3.0.1
  (C# alone, MIT); NLayer goes only to the start of an MP3 frame, so a place inside one is read up to.
* **Sound to light:** `AlsaSoundCapture` hears ALSA's inputs in one channel at 48 kHz, and its one output "What
  Lumenet plays" is the mixer's mono copy of what goes out (`SoundMixer.Hear`, `OwnSound`, taken every 10 ms on a
  thread of its own, never on the audio thread). Nothing on Linux hears what other programs play.
* **MIDI:** `AlsaMidiPorts` lists the raw MIDI devices of /proc/asound (`cardN/midiD`: the name on its first line,
  "Input"/"Output" for what it does) and `RawMidiConnection` opens /dev/snd/midiCnDd through the C library, not
  blocking, read on a thread of its own with `poll` (100 ms), bytes put together by `MidiStreamReader`; a device
  with several ports is known by its first.
* **Open DMX USB:** System.IO.Ports' `BreakState` on Unix only sends a break of a quarter of a second
  (tcsendbreak), so `SerialOpenDmxPort` opens a handle of its own first (System.IO.Ports then opens the device
  for itself alone, TIOCEXCL) and begins and ends the break with `ioctl` TIOCSBRK/TIOCCBRK (`LinuxSerialBreak`).
* **File names:** `SoundPack.SafeName` leaves out what Windows bars on Linux too, so a backup or an export made
  on a Pi can go to any PC and to Google Drive.

### Tests

`dotnet test backend/DmxBox.sln` (1174 tests; a sound up to 10 dB over its file, twice as loud at 6 dB, a track
the same as PLAYER L/R goes to +10 dB, and version 17 only for a project with one; effects in combination: Keep keeps the look of the layers, a layer
starts by its own Starts at and goes there and back over its own cycles without a jump, a ramp there and back
stands at its end where it turns, the preview's colors at full as the lights get them, and the round of bars,
rings and a checker of several colors as long as their colors take to come round; a layer switched off: it gives nothing and the others play
on, the effect itself off while it has layers and never alone, no sound heard for it, version 16 only with one;
Pause of the Sounds view holding a sound through Pause and GO of the stack until Play, and Stop at once and
back to the start; example 14, One LED bar: its one light a square wide so that a
pattern of full size gives each of its four cells a color of its own, every kind of effect but a movement on
it, its showreel, its stack and its console playing every effect; example 13, Layered effects: its lights of cells only, its heads
from the library with every attribute its effects move found on them, a gobo rotation beside a rotating gobo
wheel, and its console playing every effect; Effects 2: the patterns wipe, checker, spiral, fire and rain,
bars and rings in all their colors and sparkles in each, add, mask and subtract on top of the effects that mix
as usual and a movement that adds, square, triangle, Lissajous and drawn movements with their width, height
and rotation, runs there and back, times and offsets and the preview of a round, intensities on a zoom, a gobo
rotation and the strobe of a light of letters, layers at their speed and offset and scaled by the live size,
the bass and the beat followed and an input an effect follows heard without a console, version 15 written
and read back, and the shapes of QLC+'s EFX (an ellipse); a pixel pattern of one color on dark cells, and under its fader at
half, dimmed in its own color and never paler; only the channels the sequences light going to the pages; the way back into a show: the start options and the last
project, the live state taken and put back through JSON (the stack, a fade that goes on, effects, clocks,
sounds coming in or staying off, paused ones), the recovery asking, continuing by itself, starting clean,
opening its project or saying it is gone, the box's uptime and the light coming back in, the hub's whole round
with a show kept by one desk program and continued by the next; Go to cue live and from off, its sounds going
on or starting where they were, at the cue's moment or their start, and their places kept per project; the
guard's countdown, Keep waiting and Restart now, its server with the token and loopback origins, /api/alive; on Linux `dotnet test backend/DmxBox.Tests`, with the box simulator
built by `make -C firmware/sim` and ALSA's library for the sound: Linux's ALSA devices from a pretend
/proc/asound of a Raspberry Pi 4 with a USB sound card, a tone played through ALSA's file device and silence
heard from its null device, what the desk plays heard by sound to light, MP3 by NLayer (its format, length and
places), raw MIDI devices from a pretend /proc/asound and, on Linux, one on a FIFO, and the break of an Open DMX
USB on a pseudo-terminal; backups named as for Windows on Linux too; the Open DMX USB (each frame a break, a mark and the start code with
the levels, sent every round also when nothing changes, a port that is not there, pulled out or held by another
program, a port listed twice, a project of version 13) and sound to light (the beats and the tempo of a kick
drum, of quiet music and of music that changes its tempo, none in silence or in a steady tone, no tempo in hiss,
fast music at half its tempo, a beat where the drums leave one out, a tone in its band of the spectrum; a Sound
to light of 3, 8, 16 or 32 bars, "bars" in its file when not 3; made-up records, a band pressed together as
mastering does (`MadeUpSong`: rock, four on the floor, half time at 90 to 160 BPM), their tempo within 6 s and
kept, their beats 0 to 30 ms after the song's own; the inputs the console names, each heard once, closed when no longer named, tried again, and one
that cannot be heard with the reason; the rate on the tempo only while RATE is lit, from the first Sound to
light whose tempo counts; the lit buttons of the beat flashed on their beats for a quarter of a beat on the
page that presses the keys, and nothing without one; an input switched off; outputs heard as the PC plays
them, apart from an input of the same name, and a PC without one; the silence between the sounds of an
output; a midi.json with the sound inputs of before), with the Open DMX and the music of sim.cmd (as an input
and as an output); clocks that pause, go on and go back, with their click
or hold switched off, and buttons of the beat lit one of a group at a time; example 12; a page that stops reading holding up no other page, and let go; the console (its checks, its list of groups, a clock's units, the desk that keeps
it, its clocks with the clock set by hand, a project file of version 12 with lights and groups by their places,
the hub and undo, the consoles of examples 6 and 11, example 11 played from its console alone, and its shortcuts file; its faders
for MIDI, the desk's own or moved by the page that presses the keys, with their motors); the client, also against the simulator with two outputs, RDM
through the client (the lights the simulator finds, GET and SET, refusals, a light that is not there, answers
that come later over a line that loses packets) and through the hub with a simulated dmxbox 4, the
desk, solo, sequences and the stack with a clock the tests set by hand, the rate and its tempo, undo and the autosave, the
stage plan and its picture, fixtures, their attributes (a position and a color from two memories together), their steps and their notes, the notes, the
universes, project files with Export and Import, the examples, the import of show files and of workspaces of QLC+
(`QlcWorkspaceFile`: fixtures with the kinds the page found, packs of dimmers and RGB panels, the 2D monitor
scaled and rows without it, scenes through the patch, chasers by their speed modes, backward and ping-pong,
sequences whose steps share looks, collections, EFX and RGB matrices as effects, the first cue list as the
stack, the virtual console in pages with the groups of solo frames, Art-Net and sACN outputs, scenes sharing a
memory only when the memories run out, QLC 3's levels, files that are no workspace, a DOCTYPE that reads
nothing from outside, and hostile files: elements and frames nested 200,000 deep, numbers beyond all measure, a
chaser of 100,000 steps and more lights than a plan has), the links to the
boxes and their wiring with the blackout button, the hub, LAN with a pretend PC and a pretend phone, the
crossfades of sequences and the stack, steps of the stack and of sequences that add and releases, at random
in the order of each round, effects played by sequences, project files of version 8, a level of a memory changed
from the Memories view, and the outputs besides the boxes: the packets of Art-Net, sACN and the DMX USB Pro
byte by byte, and Art-Net and sACN on 127.0.0.1 with a pretend node and receiver, a pretend USB interface; the simulated devices of sim.cmd, the two box simulators among them with their number and their lights, and the desk finding them;
the effects: their rules frame by frame, their playback and the stack with the clock set by hand, the
shapes, the places in the run and the pixels, and project files of version 7; MIDI: the messages and their
bytes, the scales, 14 bits, the endless encoders, pickup, slots that follow the pages, held keys, the page
that presses the keys, Learn, lights and motors sent back, devices pulled out and plugged in again with
pretend ports (`MidiPretend.cs`), midi.json, the ready-made mappings, and the simulated controllers against
the desk's own ports; the sounds: the mixer with real files (levels, pan, routing, start, end and loop,
speed and pitch by the frequency, echo and reverb), the desk's faders, keys, master and MUTE with a pretend
player, the files beside a project of version 9, the ZIP of Export and Import, the hub with its upload, the
wave of a file, the tap of Listen on and its ring, the example with its files, and the steps of sounds in the
stack and in sequences with Add, Continue, releases, Stack off, Prev and new rounds; the tracks of a
pretend Soundcraft mixer: the fader law, the lists, the player, one track at a time, PLAYER L/R as the
sound section both ways (taken over when the mixer is found, the volume with the level and the fader of
the track that plays on it, back at the volume after it, a hand on L or R and on their mute, a mixer found
again, PLAYER L/R at the bottom while a stopped track sounds on), a jump in a track, a lost mixer, files and
tracks playing side by side, the finder of mixers, tracks in the project and the hub, a playlist's tracks
added as sounds; levels in decibels and files with the volume in per cent and the
category of before; LISTEN from any page; one pair of outputs; seeking in a file, the fader of a sound down with its end, Prev and Next at once and a
step played by mistake taken back, and the sound keys of the independents; the cues at moments of sounds
with the clock set by hand: followed, jumped to, waited for, learned, in a project file of version 10; the
timecode: its times and their text, MIDI timecode from quarter frames, full frames and a stream of bytes,
Art-Net timecode read and on the loopback, the stack that follows it and Learn, timecode.json, and a project
file of version 14 only beyond what 13 holds; OSC:
its packets byte by byte, the keys and faders of its addresses, the port on 127.0.0.1 with the LAN gate, a
port another program has, osc.json, and a fader moved through the whole desk program; the ZIP of each part
and of before; the backups: written whole, the oldest of their own name deleted and no other file, backup.json,
a drive that is not there, and the page's request; the updates with a pretend GitHub: newer or not, the
download checked by size and SHA-256, the stream of its steps, a GitHub that does not answer, the desk of
run.cmd; Pause of the stack's sounds (a paused voice of the mixer, the mixer's player paused once), muted
cues (Stack off stops them), and how a sound sounds changed while the stack is live; and the contract of the hub,
`hub-contract.ts`), and in `frontend/`:
`npm test -- --watch=false` (403 tests of the page; the general section on the Effects view, right of Record, without the solo keys
(`[solo]="false"`);
a sound's level over both columns, to +10 dB with 0 dB at
195 of 255 places as on a mixer's fader; the sound editor in two columns, what plays and how it
sounds, a tooltip for every field and no hints beside them; the effect's own fields over its layers, each layer's in two
columns in a card under its tab, a tooltip for every field, the live values under the preview and no long
sentences left, no spread for the sound to change in a pattern; Take layer 1 out (the next layer in its place,
or the effect out); Disabled of a layer and of the effect itself, the first field
under the layers, and none for an effect alone; Play, Pause and Stop of the Sounds view; the fields of Effects 2 in the editor (how it mixes,
rain and fire on their way, a drawn movement and its points with the mouse and the keyboard, width, runs and
times, an intensity on a zoom, the layers with their speed and the sound they follow), and the flashes of a
layer; the width a watcher of sizes tells an element; the window of a show that stopped (Continue, Start clean,
a problem, Esc), the Start part of Settings, the Go keys and the double click on the wheel, the window of a
desk program that does not respond with the guard's countdown and keys, and the offline window of a restart; the memories, effects and sounds shown, None, 1, 2 or 4
rows of each kind of faders and the pages they turn, ↺ of the Main view in Settings, the Timecode part of the MIDI tab with the port the desk tells, Timecode in the cue's
moment window and the times typed for it; the Import of a workspace of QLC+, its kinds looked for in
a pretend library of QLC+ and in a fixture file added, and the rules of that search (`qlc-workspace.spec.ts`); Sound to light on the console (what its input hears, the
lamp on each beat, a press that switches its input off, an input that is not there, an output, 16 bars of the
bands) and its settings (the inputs and the outputs of the PC, one that is not there, the bars, the tempo),
the bands as 8, 16 or 32 bars, and the lamp of its key; a button of the beat lit and flashed by the desk
program, and its settings; a clock clicked, paused and held back to its start, and clocks without their click
or hold; the Console view (a first page laid out, a group of
buttons with its clock, a flash held by a finger, a MIDI key and a shortcut, a matrix, a slider and a clock,
moving and setting up a control while laid out, a matrix of moving heads with a color wheel and its key
pressed again, a light switched off with its shutter closed, a key of the desk chosen, Del of a page that asks,
the groups with + and the Groups window, Learn and Shortcut in a control's settings, a fader of a group moved
by MIDI) and its grid, scales, colors and groups; the RDM tab (the lights read one after the other, address,
mode and name changed, a refusal, Identify switched off when the tab is left, a box without RDM, Search, a page
not connected yet); the tabs of Settings with the address and the arrow keys, the
Backup tab (the folder of Google Drive, Back up now, a Save that backs up), the About tab (the question before
an update, its steps, a GitHub that does not answer), Export as one ZIP and Import that lists the parts of a
file; OSC on the MIDI tab with its addresses; the window of a cue's moment, Learn, the moments in
the cards and on the cue sheet, the cue sheet itself, the setups of the first start and the usual shortcuts
with their reset; for the sounds the SOUND section with LISTEN and its
volume in decibels (-20 dB at first), every sound in one color, the row on Main with
Copy and Del, the Sounds view with a file added, its editor with sliders that send while they move, the wave,
the device and Listen on, Export and Import of a ZIP; Copy and Del of the Memories, Sequences and Effects
views, kept to looks and to sequences; steps of sounds with Continue in both tables; the mixer in the
Sound part of Settings with the outputs of a device of four, Find (none, several, one) and the
playlist, a track of the mixer added on the Sounds view (only while it answers) and its editor with its
level, the Stage view's master and sound sections, the steps that offer files and tracks alike and the
tracks of the playlist, the level of a sound in decibels, the wave
that seeks with a double click and with keys, the wave over the Stack view, RECORD under the page keys of the
Memories and Sequences views, and the sound keys of the independents; for MIDI the
keys of a controller pressed as shortcuts with their locks and holds, the keys of the pages shown, the lamps
and pages told, the panel, Listen, and Export and Import; for sequences Add, Release and Effect in the table,
the releases following their steps, and the steps that are on; the Mute box of a cue, the time under the
pointer on the wave, what of the sound editor works while the stack is live, and no output added
twice; a moving head whose position, color wheel and the rest come each from the fader that took it last,
as the desk program does it). `npm run lint` checks the page with ESLint:
the rules of angular-eslint, the accessibility of the templates among them (`frontend/eslint.config.js`).
The release workflow lints the page and runs the tests of the page, the desk program and the firmware
(`firmware\test\build.cmd`) before it makes Lumenet.exe.

On Windows the first packets of a new UDP flow (a socket and a receiver) can be held back for a moment while
the firewall looks at the flow, and what follows meanwhile is dropped. The tests of the network outputs
therefore play their outputs for three rounds first and count only after that; the desk itself makes up for
it with the repeats of a change.

---

## 5. The DX protocol (UDP 7000)

All integers are **big-endian**. Every message has a 12-byte header:

| Offset | Size | Field |
|---|---|---|
| 0 | 2 | magic `"DX"` |
| 2 | 1 | version = 1 |
| 3 | 1 | type |
| 4 | 4 | session ID: random per client; 0 = no duplicate detection |
| 8 | 2 | seq: +1 per new request |
| 10 | 2 | payload length |
| 12 | n | payload |

Every request gets an **ACK** (type `0x80`) back to the sender's IP and port. The ACK echoes the
request's session and seq, and its payload is `status u8` followed by data.

| Type | Name | Request payload | ACK data |
|---|---|---|---|
| 0x01 | PING | none | fw major, fw minor, flags, master, uptime_ms u32, preset mask u16, channels u16; since firmware 3.0 also supply mV u16 (0 = not measured), can u8, box number u8; since 3.1 the model u8 (which box: 1 to 4) |
| 0x10 | SET | start u16 (1-based), count u16, values[count] | none |
| 0x11 | FADE | start u16, count u16, duration_ms u32, values[count] | none |
| 0x20 | PRESET_SAVE | slot u8 | none |
| 0x21 | PRESET_GO | slot u8, duration_ms u32 | none |
| 0x22 | PRESET_CLEAR | slot u8 | none |
| 0x30 | MASTER | level u8 | none |
| 0x31 | BLACKOUT | 0/1 | none |
| 0x32 | RELEASE_ARTNET | none | none |
| 0x33 | MERGE_MODE | 0 = HTP, 1 = override | none |
| 0x40 | GET_OUTPUT | start u16, count u16 | values[count] |
| 0x41 | GET_PRESET | slot u8 | values[channels]: 512 from one output, 1024 from two |
| 0x42 | GET_INPUT | the number of the last frame the asker has, u32 (0: none) | live u8 (a frame within the last second), the last frame's number u32 (0 before the first), count u16, levels[count]: none when the asker has that frame (since 3.2, a box with DMX IN) |
| 0x50 | RDM_DISCOVER | none | none: the box searches its line again |
| 0x51 | RDM_TOD | none | searching u8, count u16, then the IDs, 6 bytes each |
| 0x52 | RDM_REQUEST | light's ID (6), sub-device u16, command class u8, PID u16, pdl u8, data[pdl] | response type u8, command class u8, PID u16, pdl u8, data[pdl]: what the light answered |
| 0x60 | BOOTLOADER | none | none: the box restarts into its USB boot loader 0.3 s later |

The PING flags byte: bit 0 = Art-Net live, bit 1 = blackout, bit 2 = override mode, bit 3 = Art-Net layer holding data.
Its "can" byte: bit 0 = RDM, bit 1 = a USB MIDI port, bit 2 = a hub with OUT for the next box, bit 3 = DMX IN. A box with firmware
before 3.0 answers 13 bytes without the last four, and UNKNOWN_TYPE to the RDM messages; firmware 3.0 answers 17,
without the model. The desk names a box by its model ("dmxbox 4"), and one that does not say by its firmware and
its address.

Status codes: 0 OK, 1 BAD_LENGTH, 2 BAD_ARG, 3 UNKNOWN_TYPE, 4 STORAGE_ERROR, 5 EMPTY_SLOT, 6 RDM_TIMEOUT (the
light did not answer), 7 RDM_BAD (its answer came spoiled), 8 BUSY (another RDM request is on its way), 9
NOT_SUPPORTED (no RDM, or no DMX IN).

**An answer that comes later:** RDM_REQUEST waits for the light, a few tens of milliseconds, so its ACK comes
when the light has answered; the box keeps the session and seq of the request for it. A retransmit meanwhile
gets nothing; one after it gets the kept ACK, as any retransmit does.

### Reliability (TCP-ish, over UDP)

* **Client:** stop-and-wait. It sends a request and waits for the ACK with the same session and seq.
  If none arrives, it retransmits the identical packet with exponential back-off.
* **Box:** for each of the 8 most recent sessions, it remembers the last seq and the ACK it sent.
  * **Same seq again:** the request is a retransmit (the original or its ACK got lost). The box replays the
    cached ACK and does **not** execute the request again. Without this, a retransmitted FADE would restart
    the fade.
  * **Older seq:** the packet is stale and has been wandering the network. It is dropped silently.
  * **Newer seq:** the request is executed, and the ACK is cached.
* **Multiple threads or programs:** give each its own `DmxBoxClient` instance (its own session).

---

## 6. Art-Net, sACN and the DMX USB Pro

What the desk sends to DMX hardware other than the dmxbox (see "Outputs besides the boxes" in section 4).
The packets are made in the `DmxBox` library (`ArtNetSender`, `ArtNetDiscovery`, `SacnSender`,
`EnttecPro`, `OpenDmx`), and `OutputProtocolTests` checks them byte by byte.

### Art-Net 4 (UDP 6454)

Every packet starts with `"Art-Net"` and a zero byte, then its OpCode, low byte first. **ArtDmx** (OpCode
0x5000) carries one universe:

| Offset | Size | Field |
|---|---|---|
| 0 | 8 | `"Art-Net\0"` |
| 8 | 2 | OpCode 0x5000, low byte first |
| 10 | 2 | protocol version 14, high byte first |
| 12 | 1 | sequence: 1 to 255, then 1 again (0 would mean "not numbered") |
| 13 | 1 | physical port: 0 |
| 14 | 1 | SubUni: Sub-Net × 16 + Universe |
| 15 | 1 | Net (0 to 127) |
| 16 | 2 | number of channels, high byte first: even, 2 to 512 |
| 18 | n | the levels, channel 1 first |

Net, Sub-Net and Universe together are the 15-bit Port-Address of a node's port (0:0:1 is 1, 1:0:0 is 256).

* **ArtPoll** (OpCode 0x2000) is 14 bytes, which every node answers: the header, the version, Flags 0 and
  DiagPriority 0. The desk sends it to each node it plays every 2 seconds, and to the broadcast of every
  network of the PC for the search of the Outputs panel (Settings).
* **ArtPollReply** (OpCode 0x2100): the desk reads the node's address (offset 10), firmware (16 and 17),
  NetSwitch (18), SubSwitch (19), short name (26, 18 bytes), long name (44, 64 bytes), the number of ports
  (173), each port's type (174 to 177; bit 7: it puts out DMX) and the low four bits of its universe (SwOut,
  190 to 193). A node with more than four ports answers more than once; the desk puts the answers together.
  A node that answered within 5 seconds is connected.
* Nodes answer at port 6454, so the desk listens there, sharing the port with other Art-Net programs on the
  PC (`SO_REUSEADDR`). Windows then hands a datagram that is sent to that port to only one of them, so an
  Art-Net program on the same PC is no reliable node for the desk (see [Checking by hand](#checking-by-hand)).

### sACN, ANSI E1.31 (UDP 5568)

One data packet for each universe, 638 bytes, every number high byte first:

| Offset | Size | Field |
|---|---|---|
| 0 | 2 | preamble size 0x0010 |
| 2 | 2 | postamble size 0 |
| 4 | 12 | `"ASC-E1.17"` and three zero bytes |
| 16 | 2 | 0x7000 + the length from here to the end (622) |
| 18 | 4 | vector 0x00000004: E1.31 data |
| 22 | 16 | CID: the desk's UUID, from `sacn-cid.txt` |
| 38 | 2 | 0x7000 + 600 |
| 40 | 4 | vector 0x00000002: data packet |
| 44 | 64 | source name "Lumenet", filled up with zeros |
| 108 | 1 | priority 0 to 200 |
| 109 | 2 | synchronization address: 0, none |
| 111 | 1 | sequence number: one count for each universe, 0 to 255 and round again |
| 112 | 1 | options: bit 6 (0x40) is Stream_Terminated |
| 113 | 2 | universe 1 to 63999 |
| 115 | 2 | 0x7000 + 523 |
| 117 | 1 | vector 0x02: set property |
| 118 | 1 | address and data type 0xa1 |
| 119 | 2 | first property address 0 |
| 121 | 2 | address increment 1 |
| 123 | 2 | property count 513 |
| 125 | 1 | start code 0 |
| 126 | 512 | the levels, slot 1 first |

* Multicast goes to 239.255.*high byte*.*low byte* of the universe (239.255.0.1 for universe 1), out of the
  adapter of the chosen network.
* A universe that stops gets three packets with Stream_Terminated and its last levels; a receiver lets go of
  the source at once instead of after 2.5 seconds.

### Enttec DMX USB Pro (a serial port)

Every message, both ways: 0x7E, the label, the length of the data (two bytes, low byte first), the data,
0xE7. The baud rate means nothing to these interfaces; the desk opens the port at 115200, 8N1.

| Label | Name | Data |
|---|---|---|
| 3 | Get Widget Parameters | asked with 0, 0 (no user data); answered with the firmware (low byte, high byte), break time, mark after break and rate |
| 6 | Output Only Send DMX Packet | start code 0 and 24 to 512 levels; fewer are filled up with zeros |
| 10 | Get Widget Serial Number | asked with no data; answered with 4 bytes of two decimal digits each, the lowest first |

The interface puts the last frame on its cable again and again. Every question but label 3 stops that until
the next frame, so the desk asks for the serial number once, right after the port opens and before the
first frame, and for the parameters every 2 seconds, to know that the interface is there.

### Open DMX USB (a serial port, no processor)

A USB serial chip (FTDI FT232R in the Enttec Open DMX USB, CH340 or CP2102 in cheaper cables) with an
RS-485 driver: the PC makes the DMX line. The desk opens the port at 250,000 baud, 8 data bits, no parity,
2 stop bits, RTS and DTR off, and every 30 ms (33 frames a second) sends a frame: the break (the port's
break state on for at least 150 µs; the USB calls make it about a millisecond), the mark after it (the
break off), then 513 bytes, start code 0 and the 512 levels. A frame takes 22.6 ms on the line and a serial
port takes the bytes before they have gone out, so the 30 ms leave room for the bytes to leave before the
next break. Nothing comes back: an open port is "sending". On Windows an FTDI interface shows a COM port
only with FTDI's serial driver ("Load VCP"); FTDI's other driver (D2XX) is not used, so the same code
runs on Linux and macOS.

### Checking by hand

`sim.cmd artnet`, `sim.cmd sacn`, `sim.cmd enttec` and `sim.cmd opendmx` (see [Simulated devices](#simulated-devices-simcmd))
show what the desk sends without any hardware. Free tools that do it as other programs see it:

* **sACNView** (Windows, macOS, Linux) lists the sACN sources of a universe with their name, CID, priority
  and sequence errors, and shows the 512 levels. It can run on the PC of the desk: sACN to this PC's
  address, or by multicast, reaches it.
* **QLC+** (Windows, macOS, Linux) takes Art-Net and sACN in: in Inputs/Outputs, choose Art-Net or E1.31 as
  the input of a universe and tick Passthrough, and its DMX Monitor shows the levels. It answers the poll, so
  the search of the Outputs panel lists it. It also drives an Enttec DMX USB Pro, which tells whether the interface itself works.
* **DMX-Workshop** (Artistic Licence, Windows) lists the Art-Net nodes of a network and shows the frames each
  Port-Address gets.
* **Wireshark** shows every packet with its fields: Art-Net, and sACN through its ACN decoder. Capturing needs
  Npcap, whose installer asks for administrator rights.

Art-Net is best checked from a second computer in the same network: on one PC the desk and the tool share
port 6454, and a frame sent to that port reaches only one of them. sACN has no such trouble, because
receivers listen at 5568 and the desk sends from a port of its own.

---

## 7. Ideas for later

* **A ready Raspberry Pi image** (the owner's plan): Lumenet for Linux and its install.sh are there (see
  [Lumenet for Linux](#lumenet-for-linux)), LAN on from the start and switched off only on the device itself.
  What remains is an image to write with Raspberry Pi Imager, made by Raspberry Pi's pi-gen (on GitHub, in
  Docker), with Lumenet installed and its screen on. The boxes need no driver there: Linux takes their network
  adapter (cdc_ncm) and their MIDI port (snd-usb-audio) as they come.
* **Open DMX USB and FTDI cables without a processor:** the PC has to make the DMX frame itself (a break, a
  mark after it, 250 kbaud 8N2). On Windows System.IO.Ports can do it through the FTDI driver's COM port
  (`BreakState`), and FTDI's D2XX would not time it better (both go through the same bus driver; D2XX may
  not be shipped with the program). But the end of a frame can still be in the chip when the next break
  begins (`BytesToWrite` counts only the driver's queue), so a sender has to wait for an empty queue and
  about 6 ms more, at 30 frames a second; QLC+ and others report flicker with such cables. The desk's Open
  DMX USB (see 6.) makes the break with `BreakState` on Windows and with `ioctl(TIOCSBRK)` on Linux, but has
  met only the simulator and a pseudo-terminal: a real cable with a DMX tester is still to come. On macOS no
  driver is known to put the break on the wire.
* **The second universe of a USB interface:** the desk sends label 6, the one universe every DMX USB Pro
  and compatible plays. A DMXking ultraDMX Pro plays it on all its outputs; its own labels 100 and 101 would
  give its two ports a universe each. The Enttec DMX USB Pro Mk2 has a second port too, behind an API key.
* **More from RDM:** fixtures of the Fixtures view made from the lights RDM found (their model, mode and
  address), the sensors and status messages of the lights, and the lights of the RDM tab marked on the Stage
  plan.
* **More for the effects:** a running text or a picture over the cells of LED bars (the pixel effects
  already work out each cell by where it is on the stage, so either would be one more pattern); a cycle given
  in beats of the tempo rather than in BPM of its own; where the heads point in degrees in the preview, for
  kinds of lights whose pan and tilt ranges are known.
* **More for MIDI and OSC:** MIDI clock and MIDI Show Control (with the beat and the sound), MIDI sent to
  other programs, and OSC sent back, so that a layout of TouchOSC shows the desk's levels and lamps
  ([MIDI controllers](#midi-controllers), [OSC](#osc)).
* **Sounds on more than one pair of outputs:** today every sound goes out on one pair (left and right) of
  one device, as the Sound part of Settings chooses. With a sound box of four outputs or more, a sound could
  have a pair of its own: a click or a backing track on 3 and 4 for the in-ears of a band while the audience
  hears 1 and 2, or a speaker hidden in the set, so that a phone rings where it stands. The owner's theatre
  needs none of it now (the PC's jack into the mixer, two speakers, the monitors from the mixer); a good idea
  for later, in the owner's words.
* **A stage in 3D** (the owner's wish, 2026-11-30): the Stage view seen in space, the lights hanging at their
  heights with their beams in the air, from any side. Neither DMXControl 3 nor QLC+ has one; programs such as
  ADJ's myDMX do.
* **LTC timecode** (the owner's to-do, 2026-11-30): timecode as audio on a sound input, from a video player
  or a multitrack, read the way Sound to light reads its input. MIDI timecode and Art-Net timecode are there
  (see [Timecode](#timecode)): LTC would be a third source for the same `Desk.SetTimecode`.
* **Plugins and scripts** (the owner's to-do, 2026-11-30, levels 1 and 2 of the proposal):
  * **Level 1, outside the desk:** a documented interface besides OSC (a WebSocket or HTTP one), so that a
    script in any language, on any computer, reads the desk and presses its keys. Nothing runs inside the desk.
  * **Level 2, scripts inside the desk:** JavaScript run by the desk program in a sandbox (Jint, for example),
    saved in the project: macros on a key ("stage to black, start sound 3, GO after 2 s"), reactions ("when cue
    7 runs ..."), and effects of one's own, a function that gives each light its color over time, as QLC+'s RGB
    scripts do. With limits of time and memory, no files and no network, and editable only with the LAN
    password. QLC+ has script functions of its own and JavaScript for its RGB matrix; DMXControl 3 loads plugins
    written in C#, a third level left out on purpose (a bad plugin could crash the desk).
* **Pushed state:** a "subscribe" message, so the box sends live output to your UI.

## Verification status

* **Smooth faders again (2026-11-30):** the owner found the channel faders less smooth than in 0.1.54. On
  a test copy in headless Edge (1920 x 1080, example 1, a channel fader dragged by the mouse 180 times,
  `Performance.getMetrics`): since 0.1.57 every move cost about 50 ms of style, ten passes over every strip
  (17 frames a second), as the rows of faders were size containers (836cecd, 100cqw); v0.1.54, built from
  its commit beside it, 0.2 ms. With their width from a watcher of sizes (`lmMeasuredWidth`) it is 0.2 ms
  again, about 13.5 ms a move in all (v0.1.54: 12), and the strips are as wide as before to the hundredth
  of a pixel (Main, Effects and Sounds, six window sizes from 2560 x 1440 to a phone, zoom 1 and 1.25). The
  console's grid had the same, smaller (4.7 ms of style a move): 0.2 ms now, the grid the same size in 12
  cases. Then the faders a sequence moves: the playback went out on every third round of the clock, so on
  Main they went in steps of 85 to 112 ms (example 2, memory 8). On every round now, as while an effect runs:
  30 a second, steps of 23 to 49 ms. A message held a level for every channel, 1.2 KB in one universe and
  16.5 KB in 16 (only 1 of the 8192 above 0); with only the channels lit it is 227 characters in both, about
  7 KB a second to each page. What every change of a fader still cost was layout, about 8 ms on Main
  (v0.1.54 6.7, so older than the rest): the browser laid out every strip of the section again on every
  frame, the cost going with the strips (half of them, half the time). Containment, fixed rows of the grids
  above, notes, keys and the scroll containers changed nothing; a fixed height on the rows box made it 0.55 ms,
  and the rows box taken out of the section's grid (`position: absolute` in its grid area, the page keys in
  theirs; on the mobile layout they stay in the flow, where the page grows with them) 0.38 ms. A drag is
  about 3.7 ms a move in all now (from 13.5; v0.1.54 12), and a running sequence costs the page about 105 ms
  a second at 30 updates (from 330 to 510). Every box of the sections stands where it stood to the hundredth
  of a pixel (`compare-layout`: Main at five sizes from 2560 x 1440 to a phone, with 4 + 2 + 1 + 1 rows where
  the column scrolls, Effects and Sounds). The first try took the rows over the page keys too: an absolutely
  positioned grid item needs all four lines (`grid-area: 1 / 1 / 2 / 2`), an end left out is the grid's edge.
* **The way back into a show (2026-11-30):** the owner's five: continue the show, no dark moment, the last
  project, Go to cue, a restart by itself with the countdown of a desk that does not respond. The backend's
  1108 tests and the page's 385 pass, with lint and the build of Lumenet.exe. On a test copy (port 5081, with
  `--Guard:On=true --Guard:RestartsDesk=true`) in Edge: example 1 live at cue 3.0 with channel 9 up by hand;
  the desk killed as a crash ends it (exit code 1): the guard started it again within a second, the offline
  window said so, the page found it again and asked ("kept it as it stood at 21:31:29, at cue 3.0"); Continue
  brought the stack back live at 3.0 with the memory and channel 9 at 180. Then the desk frozen
  (NtSuspendProcess): after 3 s the page said it does not respond, with the guard's countdown at 6 s; Keep
  waiting made it 16, Restart now restarted it at once, and the page asked again. Found on the way: the guard
  could not read the exit code of a process it had not started (it holds the handle from the start now); a
  fourth restart within 2 minutes was refused also when asked for by hand (Restart now always restarts now);
  a test desk keeping its projects beside its own files listed `last-project.json` as a project (OwnFiles);
  the Go column squeezed the cue numbers (the table is 40 pixels wider). Not tried: Lumenet.exe itself as the
  guard's program (the same code, started by the tray), a real box holding its look through a restart, and
  the Pi's systemd.
* **None, 1, 2 or 4 rows of each kind of faders, and ↺ of the Main view (2026-11-30):** at the owner's word.
  The page's 379 tests pass, with lint. On a test copy (port 5081) in Edge, measured: at 1920 by 1080 the
  first rows (2 of channels, 1 of memories) as before, faders of about 200 pixels; 4 of channels and 1 of
  memories fit with faders of 75 to 80 pixels, pages of 128 channels; 4 of each kind scroll the column of
  faders (1002 of 2667 pixels), every fader at 50 pixels and no row sticking out; channels None leaves
  memories, effects and sounds; none of any kind shows the line that says where to choose them. At 1366 by
  768 the first rows fit (faders of 83 and 93 pixels), and 2, 1, 1 and 1 now scroll (690 of 972), where
  before they shared the height with faders of about 11 pixels. A phone (390 pixels, touch) keeps its one
  column, nothing sideways. The ↺ of the Main view is as high as the views' one and at its height, dark at
  first, and its press set the fields back while the zoom stayed. A first version gave the rows after the first
  of a section 47 pixels of fader: the line at their top was counted once, not in every row's share.
* **16 universes, 512 memories, effects and sounds, and timecode (2026-11-30):** the owner's list, at their
  word: 16 universes; memories, effects and sounds 512 in the desk program, with how many each device shows
  chosen in Settings (8 to 512, at first 128, 64 and 64; shown or hidden only); None for the rows of memory
  faders; MIDI timecode and Art-Net timecode now, LTC later. The backend's 1071 tests and the page's 376 pass,
  with lint and the build of Lumenet.exe. On a test copy (port 5081) in Edge at 1920 by 1080: example 1 with
  16 universes had U1 to U16 above the channel faders and "16 (8192 channels)" in Settings; memory rows of
  None left Main without memory faders and without a sideways scrollbar, the effect row under the channels;
  with 512 memories shown the last page key of the Memories view was 481-512; the Timecode part of the MIDI
  tab, on Art-Net, showed the time a script sent to 127.0.0.1:6455 at 25 frames a second (ArtTimeCode), and so
  did the line of the Stack view; the cue's moment window on Timecode took the running time with Now. No
  errors on the page. The Timecode part said port 6454 while the test copy listened on 6455: `TimecodeView`
  now carries the port. Not tried: a real sender of timecode (a video player, a console) or MIDI timecode
  from a real device.
* **The page on phones (2026-11-30):** the owner's list. The rows of faders (`.rows.big-scrollbar` in
  styles.css: Main's four, the Effects and the Sounds views) are containers and fit their strips to their own
  width, `clamp(28px, fit, window's strip)` with `--line` the faders actually in a line: before, a channel
  size of 64 on a phone sized them for 8 in a line, so they shrank with the window while the row of 32
  scrolled anyway. Main's rows template is a variable, so the mobile layout's one column wins over the
  template of both extra rows (with effects and sounds on, Master, General and Sound had landed in
  stretched rows). General's title stands before its fader on a phone; the stack keys stay in one line;
  the Stage and Fixtures headers give their text its line; Edit of the Notes keeps its size; the Memories and
  Sequences views have a page of 8 on a phone (`viewMemoriesPerPage`; effects and sounds keep 16,
  `viewStripsPerPage`); eleven links of the top bar take two rows of six below 515 pixels of bar. Checked on a
  test copy in Edge and Chrome from 320 to 1920 pixels, at pixel ratios of 1 to 3, the default layout
  unchanged (the same strip widths), with a channel size of 64 the strips at 28 pixels on a phone and fitting
  without a scrollbar from 1150 pixels; the backend's 1062 tests and the page's 370 pass. The owner's Chrome
  (the phone of DevTools, 378 pixels at a pixel ratio of 2) then still showed a scrollbar of one pixel under
  each row (338 wide, 339 inside) with no element past the edge. The device mode of DevTools emulates touch,
  so `(pointer: coarse)` holds there, and the finger area of a fader's cap (fader.css: a pseudo-element, about
  5 pixels beside the cap, which a search of elements does not find) reached past the last fader of a line, a
  strip of 38.6 pixels for a cap of 30. Standing faders now clip it at their sides (`overflow-x: clip` under
  `(pointer: coarse)`, not on a fader with words beside its marks): a touch 4 pixels beside the cap still
  takes it, one past the fader's side no longer. Checked again with touch emulated
  (`Emulation.setTouchEmulationEnabled`; a phone's size and `mobile` alone leave the pointer fine) on every
  view with faders from 320 to 1024 pixels: no row scrolls (the Console's room scrolls by design). The strips
  keep 2 pixels to spare on html.mobile and 1 in the rows, against rounding.
* **Import of workspaces of QLC+ (2026-11-30):** at the owner's word (no export, of any format). The format
  comes from QLC+'s own source (engine and virtual console, read for this) and from 10 public workspaces, QLC+
  4.0.2 to 5.2.2: QLC+'s own Sample.qxw and nine of users on GitHub (a club with RGB matrices and collections,
  a show with 21 timelines and 58 audio functions, a pixel panel, cue lists with scripts and others), which
  stay out of the repository. All ten import and the desk takes each project; what they held
  showed what to do about memories (shared looks only when they run out), page names and the stage's scale.
  The backend's 1057 tests pass, with the page's 370. On a test copy (port 5081) in Edge, through the Import
  window and the real library of QLC+ on GitHub: QLC+'s Sample.qxw found its 3 kinds of fixtures and became 26
  lights, 109 memories, 5 effects and 4 pages of console with the colors and labels of its buttons; a workspace
  of 4.12.7 with 216 RGB matrices found 4 of its 7 kinds (the other three are not in the library) and placed
  its 32 lights as its 2D monitor has them, with 17 pages of console; the club's (5.2.2) found 1 of 3 kinds in
  the library and the other two in the `.qxf` files that come with it, added with Fixture files.
  An automated security review of the commit then found that a crafted file could overflow the stack or make
  the desk work without end (frames nested deep, a count of pages or a place beyond measure, a count of
  channels that overflowed a check); the reader and the builder now have limits for all of it, tried with such
  files (1062 tests). Not tried: a show played on real lights after its import.
* **Lumenet for Linux and a Raspberry Pi (2026-11-29):** the owner's part 3, at their word: the Linux build and
  its install first (the ready image later), sounds, sound to light and MIDI through ALSA, and the desk on the
  Pi's own screen. The backend's 1036 tests pass on Windows and on Linux (Microsoft's .NET SDK container with gcc
  for the box simulator and ALSA's library), with the page's 364. The x64 build ran in WSL's Ubuntu (a test
  copy at port 5091): example 12 loaded and saved as a show in ~/Documents/Lumenet, LAN on from the start with
  its password, the page opened from Windows as a page of the computer itself; before the fix of the folders
  its LAN password had landed beside the program. The arm64 build answered in an emulated arm64 Debian 12
  container (QEMU) after 10 s, once OpenSSL was there (Raspberry Pi OS has it; install.sh brings it). install.sh
  in a Debian 12 container with systemd: it installed ca-certificates and ALSA, made the user, started the
  service as that user and said the address and the password; installed again from a new folder it kept the
  password; `--screen` installed cage and Chromium, made `lumenet-screen` and its unit, which systemd skipped
  without a screen; `--remove` left /var/lib/lumenet. Not tried: a real Raspberry Pi and its screen, and a
  sound card, a MIDI controller or an Open DMX cable on Linux.
* **Open DMX USB and sound to light (2026-11-29):** the owner's first two picks from the comparison with QLC+;
  the same day, at the owner's word, sound to light moved from the MIDI devices into the console (each Sound to
  light names its input, buttons of the beat flash on its beats), and a clock of the console pauses with a
  click and goes back with a hold. The backend's 1012 tests and the page's 360 pass, with lint and the build of
  the page. On a test copy of the desk (port 5081) an output Open DMX USB at the port of `sim.cmd opendmx` said
  sending, and the simulator took 34 frames a second, each after its break, with channel 1 at 11, 22 and 33 as
  the desk set it. With example 12 and `sim.cmd music --bpm 128` (the test copy's default input): with RATE lit
  the rate went from 100 to 128 BPM; lit buttons of the beat flashed 17 times in 8 s (every beat) and 4 times
  (every 4th), each 103 to 126 ms long; White every 2nd lit put out White every beat; with the input off nothing
  flashed and the rate stayed; after + twice (136 BPM) the rate followed. In a browser at 1600 by 900 the Sound
  to light and the clock fill their squares exactly (before, they stood 18 and 2 pixels over at the right and
  the bottom); example 6's countdown showed 00:20:00 after a click (00:20:01 before), stood at 00:19:58 after a
  second click, and was back at 00:20:00 after a hold of a second. No Open DMX USB cable (the owner has none
  yet) and no microphone were tried: the test copy hears only the simulated input. Later that day, at the
  owner's word, a Sound to light can listen to an output of the PC as well (1015 and 362 tests): on the test
  copy, example 12 with its Sound to light controls on the simulated music as an output heard 128 BPM, the
  rate went to 128 and a button every beat flashed 17 times in 8 s; its settings showed Inputs and Outputs
  and its face "Output: Music (simulator)". A test copy with the PC's own devices (`--Sound:Output=` after the
  usual none) listed the PC's outputs and heard the default output in loopback with nothing playing: level 0,
  and the view still came 14 times a second (the silence between). Music on a real output was not tried.
  Then the owner played a mastered rock song of 158 BPM on an output and saw no tempo; given the file (kept
  out of the repository), the tracker of then found 53 beats in its 3 min 56 s and 105 BPM after 100 s. The
  new one (hits in 26 bands, the tempo by autocorrelation, beats on its grid; 1022 tests) found 158 BPM after
  4.6 s and kept it to the end, with 598 beats on the tempo that lie 10 ms (RMS) from a straight line of
  158.00 BPM. Windows gave the default output's sound every 5 ms (10 at most) while digital silence played
  on it, so the silence between is never put into music. Then, at the owner's word, a Sound to light shows 3,
  8, 16 or 32 bars (1026 and 364 tests): on the test copy with `sim.cmd music`, example 12's page Heads
  showed its 16 bars and Bars with 16 lit, and the page Music set to 32 showed the kick in the lowest bars
  and the simulator's hiss in the highest; over 3 seconds every band moved (up to 0.91 in the lows, 0.31 in
  the highs).
* **Five boxes, all with 3-pin XLRs (2026-11-29):** at the owner's word boxes 1 to 3 became boxes 0 to 2 (box 0,
  the Pico, for development and for showing the desk), box 4 stayed, and a new box 3 is box 4 without DMX IN and
  MIDI. Every DMX socket is a 3-pin XLR: on the routed boards of boxes 2 and 4, J4 and J8 became 1 × 3 headers
  whose pins sit where pins 1 to 3 of the 1 × 5 ones sat (pins 4 and 5 were never wired), with no new routing.
  Box 3's parts sit where they sat on box 4's board before DMX IN. FreeRouting left one connection at the RP2040
  open twice (USB D+ to R20), so box 3 took that board's tracks of 2026-11-27, matched to its nets through the
  pads, without those of the MIDI parts, and its pours and stitching vias were made again. ERC and DRC (with the
  nets of the schematic) have nothing to report on all five boards, and every part JLCPCB fits was in stock
  (box 3: 90 parts, 10 extended). The firmware builds for boxes 0, 2, 3 and 4, and with XC32 for box 1; its PC
  tests pass (`test_net` 230 checks, `test_net3`, `test_net2` and `test_net0` 226 each, `test_rdm` 235,
  `test_line` 56), and so do the backend's 965 tests and the page's 353, with lint (one page test failed once
  while Blender and FreeRouting ran beside it, and passed in three runs after). The `flash.cmd` of boxes 0 to 2
  still named the old files: fixed, not run. Nothing of box 3 is built.
* **A page that stops reading (2026-11-29):** the backend's 965 tests pass. On a test copy of the desk (port
  5081) with example 11 and an effect running, one client stopped reading its connection: before the change
  another client's call waited 9.2 s and the playback stood still meanwhile; after it every call took 0 to
  2 ms and the playback kept its 30 updates a second for 45 s. The first change (no limit of what a page
  leaves unread) let a page that keeps its connection alive without reading make the desk hold ever more;
  a review of it found that, and the hub's own manager took its place the same day. With it the silent
  client was gone after about 10 s, and with a new one every 15 s the desk's memory stayed at 70 MB from
  the first 45 s on. `SlowPageTests` fails without the manager (a call waits past the test client's 5 s)
  and passes with it.
* **The console (2026-11-28):** the backend's 963 tests and the page's 353 pass, with lint and the build. Seen
  in a browser on a test copy of the desk (port 5081) with example 6 and its console: at 1600 by 1000 and
  1920 by 1080, laid out with Edit, as a tablet of 1180 by 820 (no scrolling) and as a phone of 400 pixels
  (squares of 46 pixels, scrolling sideways). Example 11, a concert played from the console alone, was made on
  that copy (SetConsole took its four pages whole), and its pages and stage plan seen there at 1920 by 1080,
  as a tablet and as a phone. Then the second round, seen on the same copy: Clear and Groups above the page,
  the Groups window, a button's and a slider's settings with MIDI and shortcuts, and the MIDI tab of Settings;
  then clocks in hours, minutes and seconds, BPM and dB over their numbers (the General section 68.56 pixels
  wide at 99 and at 128 BPM), and the scale of the faders in decibels, upright and lying. Then latest
  takes precedence by parts, read as Art-Net on loopback from that copy with example 11: Singer, White and
  the dimmer up gave every head the singer's pan and tilt, the wheel on white, the shutter open and full, and
  so did the other order (dimmer, Audience, Red, then Singer kept red); the shortcuts file came in through
  Import with Keyboard ticked (the 13 usual shortcuts kept), and 3, Shift+Q and Shift+S played look 3, Singer
  and Red. Then the page Moods of example 11, read the same way: each of its 12 scenes gave its mood's
  color wheel, the shutter open and the dimmer, the heads swaying on the singer (slow), circling around
  Crossed (medium) or drawing eights over the audience (fast), and the backs and bars from a quarter up to
  full (a breath from half, a wave, a beat); Party's colors ran over the PARs, and a look of Busk took the
  scene down. Then the page Motions: each of its eight movements moved the heads around its own center, the
  two new colors turned the wheels, Roll stepped through the slots and Flip between red and blue; in a
  browser one movement and one color stayed on at a time, a color effect took the place of a color and the
  other way round. Found on the way: a page that stopped reading its connection (the headless browser
  here) held up every call that tells all pages, for seconds; fixed the next day (see above). Not tried yet: a real tablet with several fingers at once, and
  console keys on a real MIDI controller (the page's tests press them as a key of a controller reaches it).
* **DMX IN of dmxbox 4 (2026-11-28):** a socket of its own beside DMX OUT (a male XLR on J8), its receiver on
  the isolated side of DMX OUT. The board grew to 86 × 82 mm; ERC and DRC (with the nets of the schematic) have
  nothing to report, FreeRouting routed it at the first attempt, and every part JLCPCB fits was in stock. The
  printed case is 123 mm wide for the four sockets. The aluminium case moved to JLCMC's K119-12063-H7-L130 (120 ×
  63 × 130 mm, split): its holes come from JLCMC's STEP and were checked in Blender's pictures, not in a real
  case; the male XLR-5W-C is taken to have the female's cut-out until its drawing is at hand. Firmware 3.2: the
  PIO receiver builds for box 4 without a warning but has not met a real line (its timing is the SDK's uart_rx
  example's); `dmx_in.c` and `GET_INPUT` pass the PC tests (`test_rdm` 235 checks, `test_net` 230, 226 for
  boxes 3 and 1); the simulator takes a console's frames on `--console-port` (a .NET socket closed at once after
  sending lost its datagram on Windows: the senders keep theirs open); the desk's side (the box link,
  `DmxInPorts`, the mapper, Learn, the MIDI view, `sim.cmd dmxbox --console`) passes the backend's 936 tests and
  the page's 330.
* **dmxbox 2 (2026-11-28):** box 1's board with a PIC32, made with the shared scripts: ERC, the net list and DRC
  (with the nets of the schematic) have nothing to report, FreeRouting routed it at the first attempt. The PIC's
  pins come from its datasheet (DS60001168L), the USB-C socket's from GCT's drawing of the USB4085. Its firmware
  (`firmware/pic32`) builds with XC32 v6.00 without a warning, and its DMX line passes `test_line` (56 checks),
  which noticed four of six mistakes planted in it: no listening, no quiet line after an answer, too long a time
  for RDM between frames, and listening on after the whole answer had come; the two it let pass (how a break and
  a framing error are told apart) change nothing with the pretend lights. `flash.cmd` has not run: neither MPLAB
  IPE nor a programmer is at hand. Nothing of it is built.
* **dmxbox 1 (2026-11-28):** made with the shared scripts: ERC, the net list and DRC (with the nets of the
  schematic) have nothing to report, FreeRouting routed it at the first attempt. The RKK's footprint comes from
  Recom's datasheet (Rev. 5-2026), the rest from KiCad's library; KiCad's 3D models show the Pico on its socket
  strips, its micro-USB in the case's opening. Its firmware builds without a warning and `test_net1` passes.
  Nothing of it is built.
* **dmxbox 3 and the shared scripts (2026-11-28):** box 4's scripts split into the code all boxes share
  (`boxes/scripts`) and what is box 4's; they make box 4's schematic, board placement, JLCPCB files and cases
  exactly as before, and its pictures within one step of brightness. Box 3 made with them: ERC, the net list and
  DRC (with the nets of the schematic) have nothing to report, FreeRouting routed it at the first attempt, and
  every part JLCPCB fits was in stock (65 parts, 9 extended). Its firmware builds without a warning, and
  `test_net3` passes. Nothing of box 3 is built.
* **Four boxes (2026-11-28):** the folders of `boxes/`, and dmxbox 3 renamed dmxbox 4. Its board was not routed
  again: the names in its KiCad files and on its silkscreen changed, and five ground vias moved off printed
  letters; ERC and DRC (with the nets of the schematic) still have nothing to report, and JLCPCB's BOM and
  placement files are the same as before. The firmware tells its model in PING (3.1): it builds for box 4 without
  a warning, its tests pass (`test_net` 224 checks, `test_rdm` 222), and so do the backend's (928) and the
  page's (329).
* **dmxbox 4, then called dmxbox 3 (2026-11-27):** drawn in KiCad 10 by scripts; ERC and DRC (with the check that the board's nets
  are the schematic's) have nothing to report, and every part JLCPCB fits was in stock. All SMD since the same
  day: the footprint of the DC-DC module and its pins (1 GND, 2 Vin, 4 0V, 5 +Vo, 8 free) come from Mornsun's
  datasheet of the B05_XT-1WR3 series (2022.01.08-A/5), and EVISUN's datasheet of the part JLCPCB fits (V1.0)
  gives the same pins, pads and size; SW1's footprint comes from kangshen's drawing KE-DSPV-008-S-A. The case's
  holes come from JLCMC's own STEP of K90-9848-H6-L120 and the drawings of the XLR-xG-C (its 3-pin version) and
  the NYS325 (REAN's DXF); they were checked against the board in Blender's pictures, not in a real case. The
  printed case (make_print_case.py) has not been printed yet either. The firmware builds with
  Pico SDK 2.3.1 without a warning; its tests on a PC pass (`test_net` 224 checks, `test_rdm` 222), and so do the
  simulator's RDM checks over the DX protocol and Art-Net. **Nothing of it has been built or run on hardware
  yet:** the board, the hub chain, the 5 V of OUT, RDM with real lights, the timing of the line (break, the
  switch to listening) and MIDI wait for the first boards.
* **Pin orders:** checked against the pinout of the Pico and the datasheets of the 6N137, the SN75176BP
  (same pins as the MAX485) and the Recom RKK-0505S/H (Rev. 5-2026).
* **Board routing:** 12 nets on 34 tracks, all on the bottom, pass a script check for clearance (0.25 mm),
  connectivity and the isolation gap. Supply tracks are 0.6 mm wide over their whole length. Three of the
  Pico's eight ground pins have a track. It is a drawing, not a manufacturing dataset, and no board has been built.
* **USB socket and box:** the socket's position comes from KiCad's 3D model of the Pico. The fit of a real
  plug in a real box has not been tried.
* **Network stack, address server and main program:** pass 198 checks on a PC (`firmware/archive/pico/test`), built with
  the PC compiler against stand-ins for the Pico and the USB library.
* **Engine, Art-Net and DX protocol:** pass 14 end-to-end tests of the .NET client against the simulator,
  including a run with 30 % packet loss in both directions.
* **Firmware on a real Pico (2026-11-18):** built on Windows with Pico SDK 2.3.1 and Arm GNU Toolchain
  14.2.Rel1, without warnings, and flashed onto a Pico with nothing connected to its pins. On one Windows 11
  computer the box appears as a network adapter, hands out 192.168.7.2 and answers ping. These commands of
  the `dmxbox` tool work against it: `ping`, `discover`, `set`, `get`, `fade`, `master`, `blackout`, `artnet`,
  `release-artnet`, and saving, showing and clearing a preset. Windows first refused the adapter (code 10);
  the correction in `usb_net.c` cured that.
* **Circuit on a breadboard (2026-11-18):** built after the [breadboard plan](boxes/box0/perfboard/README.md#building-it-on-a-breadboard).
  The isolated supply reads 5 V. A multimeter at the XLR jack (pin 3 against pin 2) shows what was calculated
  for a DMX signal with the right polarity: 4.28 V on the resting line, about −2.5 V with all channels at
  zero, and a positive reading with all channels at full. Both buttons work: SW1 switches blackout on and
  off, SW2 fades to preset 0 in 2 s.
* **Lumenet desk (2026-11-18):** the backend passes 212 tests and the page 36. The page was operated in Chrome
  against the real backend: levels, memories, the four functions, notes, the independent keys, and saving,
  loading and starting a project. The owner then used it with the box and a real light, and it worked.
* **Lumenet, second day (2026-11-19):** the two views, the master section, the channel faders that follow a
  memory fader and the two note lines were checked in Chrome on a test copy without a box, at five window
  sizes. Not yet used by the owner, and not with a box.
* **Sequences and the stack (2026-11-19):** the backend passes 274 tests and the page 43. On a test copy
  without a box a sequence of four steps was built and run (the channel faders followed it), and a stack of
  four steps was built, reordered by dragging and by typing a number, played, paused, and saved and loaded
  with a project. Not yet used by the owner; no light has been driven by a sequence or the stack.
* **Rec seq and the live stack (2026-11-19):** the backend passes 287 tests and the page 52. On a test copy
  without a box a sequence of eight steps was recorded with Rec seq (the keys showed their step numbers) and
  ran in a loop; the stack was taken live, went round from its last step to its first by itself, and the
  lock was tried in every view. The layout was looked at in Chrome at five window sizes, from 390 × 844 to
  1920 × 1080. The list of numbers itself, when open, is drawn by the browser and was not looked at in a
  picture. Not yet used by the owner, and not with a box.
* **A real DMX light (2026-11-18):** one light with four RGB cells (12 channels from address 5) on the
  breadboard build showed everything correctly: each of the 12 channels alone and in the right order, full
  white, a fade to dark, and a fade from red to blue, without flicker.
* **Perfboard plan (2026-11-19):** 89 legs, one insulated wire and tracks for all 12 connections pass the
  script's check, and the check notices all 19 planted mistakes. The sizes of the parts in the plan come from
  the parts list, not from measuring the parts.
* **Perfboard (2026-11-19, evening):** soldered by the owner after this plan, with the second Pico in it.
  The light stayed dark at first: two tracks were open, found with a multimeter (the data track from U3 pin 6
  to R4 and U5 pin 4, and the 5 V run that feeds U3 and R4). With both mended, their light at address 5
  follows the box.
* **Lumenet on small screens (2026-11-19):** the layout was looked at in Chrome at seven window sizes, from
  320 × 568 to 1920 × 1080, with an emulated finger and with the mouse.
* **Example project (2026-11-19):** made on a test copy without a box, through the hub and the template
  window of the page, and saved by the desk itself. The backend passes 319 tests, among them four that load
  the example, save it again unchanged and check that no step or key points at an empty memory; the page
  passes 70. The notes were checked in Chrome at 1920 × 1080: none is cut off under its fader.
* **Import of show files (2026-11-19):** the backend passes 367 tests, 48 of them for the import: the reader
  of the format, with the examples of Strand's "Guide to ASCII Cues" and ETC's labels, the making of the
  project, the hub, and a file of 3 MB. The page passes 75. On a test copy without a box the example show file
  was imported in Chrome at 1920 × 1080 and 1366 × 768: the report, the memories with their notes and the 14
  steps of the stack came out as planned, and a file that is no show was refused with a message.
* **Settings, keyboard and the stack on Main (2026-11-20):** the backend passes 384 tests (32 + 32 keys of
  the independents in project format 4, projects of versions 1 to 3 still read; the LAN address and password),
  the page 95. On a test copy without a box, in Chrome at 1920 × 1080: the stack section on Main and the
  previous step on the Stack view, Play 93 × 67 pixels beside Prev, Pause and Next at 58 × 50; 8 channels on
  a page (64 page keys in three columns, no scrollbar), 128 (the rows scroll sideways, the memories with the
  channels, the page itself does not); 32 + 32 independent keys in two columns; the lettering from ×0.7 to
  ×1.5 with every key's lettering inside its key; a shortcut recorded and used (Ctrl+B for Black out);
  listening picked a key without pressing it, a locked Play included. Phones of 390 and 360 pixels: the five
  view links fit, and no view scrolls sideways (before, the four links were 3 pixels too wide at 360).
* **The stack wheel, keys under the faders and the Keyboard view (2026-11-20):** the page passes 109 tests
  (the backend did not change). On a test copy without a box, in Chrome: at 1920 × 1080 the wheel of 3 and of
  9 steps with every key of the side column at full height and the master fader 260 pixels high, the wheel
  rolling to the next step; at 1366 × 768 a wheel of 3 (also when 9 are asked for) with all keys 28 pixels
  high (before, the stack keys were about 12). A channel key to full and back to zero; one row of channels
  over two of memories; 128 channels on a page with scrollbars 18 pixels high, the channels scrolled without
  the memories; the Memories and Sequences views unchanged by it, the notes in the cells of the Memories
  view; no independents with 0 + 0 keys; Listen picked a key low in the list of the Keyboard view, which
  scrolled to it while the page and its top bar stayed in place; at ×1.5 with 64 channel pages every key
  holds its lettering. Phones of 390 and 360 pixels: the six view links fit, nothing scrolls sideways.
* **Autosave, undo, Flash, Tap and settings in the project (2026-11-20):** the backend passes 411 tests and
  the page 116. On a test copy without a box, with its own autosave file, in Chrome: a change kept within
  five seconds, the test copy's desk program stopped hard and started again, and the work was back under its
  name and file, unsaved, with the message in the top bar; once saved, the file went. Undo took a note back
  and Redo made it again, also with Ctrl + Y. Flash (now Solo) held a channel at 255 while the mouse button
  was down and let it back to 0. Three taps 0.4 seconds apart set a running sequence (137 a minute, with the
  delay of the clicks; Tap became Rate the same day). Channel size 16 went into a saved project, stayed with
  a new one and came back with a load. At 1920 × 1080 every key of the side column at full height and the
  master fader 278 pixels high; at 1366 × 768 all keys 26 pixels or more and the fader 60. The top bar fits
  at 1920, 1366, 1280, 1000 and 800 pixels and on phones of 390 and 360.
* **Solo, Rate, the colors of the keys, the autosave setting and tabs in the Keyboard view
  (2026-11-20):** the backend passes 412 tests and the page 122. On a test copy without a box, with its own
  autosave files, in Chrome at 1920 × 1080: the master section from top to bottom Clear, Solo, Black out,
  the level, the fader (178 pixels), Rate, the wheel and ×1.00, every key 33 pixels high and nothing
  scrolling; Solo and Pause white on Main and in the Stack view. Rate dark: the mouse wheel did not turn the
  wheel. Rate lit: one notch gave ×1.06, a drag of 60 pixels to the right ×1.88 with the dot turned 165°, the
  desk program had Rate on at 1.88, and a double click gave ×1.00. Solo held a channel at 255 and let it back
  to 0. The stack wheel's numbers 19 pixels high (13 before), three steps in sight. The Keyboard view: eleven
  tabs in one line; "black" gave Master 1/4 and 0 in the ten others. Autosave every minute, then every 5
  seconds with the file written within them, then off with the file gone. Pause made pink went into the
  project and onto Main, and All the usual colors took it back. At 1366 × 768 every key 20 pixels or more,
  the fader 50 and the rate wheel in sight; phones of 390 and 360 pixels with Rate and its wheel in a line
  of their own and nothing scrolling sideways.
* **The Stage view (2026-11-20):** the backend passes 430 tests and the page 132. On a test copy without a
  box, in Chrome: the example show got its plan of 14 lights through the hub and was saved by the desk
  itself. With Full stage up and a few channels set by hand, the back lights glowed blue, the front wash
  warm white, the two pot lights red at two levels and the hazer showed its level; with the rainbow and the
  fire running, the LED bar and the pot changed color as they played. In Edit a light was chosen (the
  panel showed it) and a drag of one square moved the mirror ball by exactly one square. The plan fits at
  1920 × 1080 and 1366 × 768 and on phones of 390 and 360 pixels, and the seven view links fit at 1920,
  1366, 1280, 1000 and 800 pixels and on those phones (from 1300 to about 1330 pixels a project name like
  "Example show" loses its last letters, as names are meant to). Not yet compared with a real rig.
* **General, the rate fader, the lights' faders, shapes and a picture (2026-11-21):** the backend passes 435
  tests and the page 136. On a test copy without a box, in Chrome: RATE was said not to work; on the desk
  program of that day a looping sequence of the example changed its step 12 times in 4 seconds with RATE
  dark and 47 times lit at ×3.98 (with the wheel), then 48 times at ×4.00 with the new fader (six arrow
  keys up); the fader dragged to the bottom gave ×0.10 and a double click ×1.00. Main at 1920 × 1080:
  MASTER over RECORD, GENERAL over STACK, then IND, every key 32 pixels high, the rate fader 527 and the
  master fader 687 pixels, nothing scrolling; at 1366 × 768, 1600 × 900 and 1280 × 1024 every key 38 pixels
  or more and both faders 120 or more; phones of 390 and 360 pixels without sideways scrolling. On the
  Stage view a click on the LED bar showed its four faders; its red fader to full made it red and channel 11
  of the desk 255. Made square and four squares wide, it lay on the lines of the grid and turned red all
  over with its one cell. A picture of 2400 × 1500 pixels chosen as a file came out as a JPEG of 68 KB, the
  stage fitted to it, under the stage and then under the whole plan, and went again with Remove.
* **Solo up, Solo down, and the stage of the project (2026-11-21):** the backend passes 440 tests and the
  page 137. On a test copy without a box, in Chrome, with the example show and Full stage up: with Solo up
  lit, Channel key 3 held on Main, the desk program had that key as held and a second page's stage plan
  showed Front left lit and every other light dark; let go, all came back. With Solo down lit, memory key 4
  (Full stage) held: its fader went to 0 and its lights dark, and back to full when let go. New gave an
  empty stage; loading the example brought its 14 lights back. General holds its four keys and the rate
  fader at 1920 × 1080, at 1366 × 768 (keys 41 pixels, fader 76) and on a phone of 360 pixels.
* **The Stage panel always there, sizing on the plan, double click and Clear (2026-11-21):** the backend
  passes 440 tests (unchanged) and the page 140. On a test copy without a box, in Chrome at 1920 × 1080: the
  plan kept its place and size (1155 × 924 pixels) with no light chosen, with one chosen and in Edit. In
  Edit the cursor over the LED bar showed ew-resize at its left and right edges, ns-resize at the back and
  the front, nwse-resize and nesw-resize at the corners and move in its middle; its right edge dragged two
  squares out made it 6 squares wide with its left edge where it was, and its front right corner one square
  down made it 6 by 2. A double click on it put its four channels to 255 and the next one to 0, in Edit too
  (where it stayed put); Clear put the lights of the plan to 0. Made RGB in 10 cells, all eight fields stood
  beside their labels inside the panel. On a phone of 390 pixels the panel lies under the plan, with nothing
  scrolling sideways.
* **Fixtures (2026-11-21):** the backend passes 450 tests and the page 159. In the tests: of two memories that
  hold a moving head at two places, the one raised last gives the place, as stored (a memory fader at half
  does not move the head half way), and the one before gives it again when that one goes down; a fader
  moved later takes its own channel only; a memory that does not hold the head leaves it alone; a sequence
  of two memory steps gives the head what its step gives; the master and blackout leave pan and tilt where
  they are; limits of 60 and 50 per cent gave 153, 128 and an orange 128, 64, 0. On a test copy without a
  box, in Chrome at 1920 × 1080: a new light of the example was made an American DJ Inno Pocket Spot from
  the library on GitHub (it offered the 9- and 11-channel modes; 11 channels, PFTFXXSDXXX). On the
  Fixtures view its key brought its dimmer to full and opened its shutter (8), a press on the pad three
  quarters across and a quarter down gave pan 191/255 and tilt 64/0, and Red of its color wheel turned the
  wheel to 8. A group of the head and the LED bar was made, and its fader took both down. The eight view
  links fit in one line from 1920 down to 800 pixels, and in two rows of four on phones of 390 and 360
  pixels, where the panel lies under the strips.
* **Steps of fixtures and groups (2026-11-21):** the backend passes 455 tests and the page 163. In the tests:
  a sequence of a fixture in red and a group in white gave 255, 0, 0 and then both pars at 128 (the RGBW one
  in its white channel); a step of a moving head gave its dimmer, opened its shutter (8) and left its pan; in
  the stack a fixture step moved the par's faders up over 2 s and the next step opened the head's shutter at
  once while the par went down; the project file names fixtures and groups by their place in its lists (a
  light that is gone as 0) and keeps the color. On a test copy without a box, in Chrome: a sequence of the
  LED bar in red and a group of the four back lights was put together in the table (Fixture, Group and the
  color box), and played the LED bar in red only; Rec seq with the keys of the Fixtures view put in a fixture
  step and a group step, and the key showed its step number; a Chase template over the group in blue made
  four fixture steps; a stack step of the group put the faders of its four lights to 200.
* **The order of the views, the palette of the key colors and red ✕ keys (2026-11-21):** the backend passes
  456 tests and the page 168. In the tests: views left out of the top bar and put in another order with ▲
  and ▼, in Settings and in the top bar alike, with the keyboard focus going with the arrow; a desk without
  Main opened on the first view of the new order; ↺ brought every view back in the usual order; a key color
  taken from the palette and one from Other; a project file and settings that still spell color the British
  way kept their colors, and are written the new way. On a test copy without a box, in Chrome at 1600 × 1000: Enter on ▲
  of Keyboard moved it twice to the left in the top bar with the focus staying on the arrow, ▲ of Main at the
  top went dark and the focus went to ▼, and ↺ gave the usual eight links; the palette of Pause offered the
  six colors with White ringed, and Red took it; the ✕ keys of the Sequences, Stack and Keyboard views were
  red, with a red edge under the pointer. The two drawings whose notes spelled color the British way were
  made again by their scripts; everything else they draw came out the same.
* **The palette of a key color closes on a press outside (2026-11-21):** the page passes 168 tests; in them a
  press elsewhere on the page closed the palette, a press on Other in it did not, and Esc closed it with the
  keyboard focus back on the color. On a test copy without a box, in Chrome at 1600 × 1000: a click on the
  hint, on the title of the views and on an empty corner each closed it; a click on another color opened that
  one instead; Esc, and a color taken with Enter, put the focus back on the color with its ring, and a color
  taken with the mouse put it there without one.
* **Notes, Export and Import, settings per device and six examples (2026-11-21):** the backend passes 474
  tests and the page 184. In the tests: the notes of a project in its file, in the history (typing that goes
  on is one step), locked while the stack is live and gone with a new project; a file of an earlier version
  with the settings of the PC read without them; a project exported and imported back in place of the open
  one, a stage imported in place of the project's and undone; every example opens without a file, with
  notes, in the current format, without settings, and with every memory, light and group its steps and keys
  use; the notes shown with only their marks (a script, a picture and their handlers taken out); Export and
  Import with nothing checked at first, .ASC taken alone, and nothing imported when a checked part is
  missing. The example files were made by a script and written by the desk program's own code; their notes
  come through the page's cleaner unchanged. On a test copy without a box, in Chrome at 1600 × 1000: Load
  listed the six examples and opened "3 Fixtures and the stage" without a file and with nothing to save;
  Notes showed its notes, Edit went from faint to full and put the keyboard in the text; a word typed,
  chosen, made bold, red and large lit B and ringed red, and went to the desk program (the page loaded
  again showed it); Export with Project, Settings and Keyboard saved one file with those three parts; a new
  project took the stage of that file with Import (10 lights, and Undo offered "importing a stage"). At
  390 × 844 the tools of Notes went into two lines with Edit at the right, and nothing scrolled sideways.
* **The library of QLC+ beside the Open Fixture Library (2026-11-22):** the backend passes 475 tests and the
  page 187. In the tests: both lists in one, each light with its library, kept for a week each; one library
  out of reach leaves the other's lights; ADJ finds American DJ and "flatpro" finds Flat Pro; QLC+'s newer
  files (a preset per channel) and older ones (groups, a byte for the fine part, Colour and Color) made into
  letters, fine channels, ranges with their colors (none for a slot of two colors) and an open shutter; a
  name with a sign such as "+" written for its address, and a name that leads out of the library refused;
  the desk program takes QLC+'s names of files as where a kind of light is. With the real libraries: of 84
  lights of QLC+ (the user's Dotz Bar 1.4, Inno Color Beam Quad 7 and CLP Flat Pro series, and every
  21st light of the list) all were read, and all 247 of their modes passed the desk program's own check of
  a kind of light; the Dotz Bar 1.4 in 12 channels is four cells of red, green and blue. On a test copy
  without a box, in Chrome: the window counted 666 lights of the Open Fixture Library (7 of them have
  capitals in their file names, which it had left out before) and 1,781 of QLC+; "adj dotz bar" found the
  Dotz Bar 1.4 of QLC+, and its 12-channel mode made the light a bar of four cells.
* **What the channels of a fixture do (2026-11-22):** the page passes 189 tests. In the tests: the list of a
  strobe with the values of each choice; the line under the faders before a fader moved and after (a fader
  moved to 32 said "S (4) at 32: Open (32 to 63)", and a screen reader hears "32, Open"); the pointer on a
  letter with all its values; a strobe of the Open Fixture Library named with its speed and at random. The
  moving head of the examples "4 Moving heads" and "6 Concert" was read again from the library for these
  names. On a test copy without a box, in Chrome: the Ultra Hex Bar 12 of ADJ from the Open Fixture
  Library in 12 channels showed its strobe as Closed (0 to 31), Open (32 to 63), Strobe, slow to fast (64 to
  95), Open (96 to 127), Pulse, slow to fast (128 to 159), Open (160 to 191), Random strobe (192 to 223) and
  Open (224 to 255); a color opened it at 32 ("32, Open"), and the strobe moved to 64 said "S (8) at 64:
  Strobe, slow to fast (64 to 95)" under the faders.
* **A strobe on the Stage view (2026-11-22):** the page passes 194 tests. In the tests: no strobe with the
  shutter open or closed, or in a range that does something else; the kind (strobe, pulse, ramp, at
  random) and the speed from the range (Hz at the place of the value, "fast to slow" turned round); a light
  of letters strobing above 9; a strobe speed channel without ranges ignored beside a shutter with ranges;
  the flashes on the screen (1.5 a second as they are, 11 as 2.5, 20 and more as 3); on the plan a bar at 20
  Hz flashing every 0.333 s with "⚡ 20 Hz" over it and in its title, and nothing while it gives no light.
  On a test copy without a box, in Chrome, with the example "4 Moving heads": the left head, its dimmer up
  and its shutter at 96 ("Strobe, 0.3Hz to 19Hz"), flashed on the plan every 0.381 s with "⚡ 13.3 Hz"
  over it; with less motion asked for it stopped flashing and kept the mark.
* **The color window of a step (2026-11-22):** the page passes 194 tests. In the tests: a press on Blue, then
  Red, left the window open, said "Chosen: #ff0000" and sent nothing; Use gave the step red and closed it;
  the window opened again on the step's color, White chose no color, and Cancel sent nothing. On a test copy
  without a box, in Chrome, with the example "3 Fixtures and the stage": the window of step 2.0 opened on
  its blue, Red and a drag across the field changed the color chosen while the window stayed open (also with
  the drag ending outside it), and Use closed it.
* **Left and right Ctrl and Alt in shortcuts (2026-11-22):** the page passes 198 tests. In the tests: the side
  of Ctrl and Alt in a shortcut as their own presses said it, no side when both are down or the side was not
  seen, AltGr as Right Alt without its Ctrl (and with a right Ctrl held with it), and the names "Left Ctrl +
  Z" and "Right Alt + 1"; on the desk, Set with the left Ctrl and B gave Black out "Left Ctrl + B", the right
  Ctrl and B then did not press it, and Undo's Ctrl + Z, which has no side, worked with the right Ctrl;
  AltGr and B pressed a Black out set earlier as Ctrl + Alt + B, and Set with them gave "Right Alt + B",
  which they then pressed. On a test copy without a box, in Chrome at 1600 × 1000: Set gave "Right Ctrl +
  B" for Black out and "Left Alt + C" for Clear; on Main the left Ctrl and B left blackout off, and the
  right Ctrl and B switched it on and, pressed again, off. The keys came from the test script, not from a
  keyboard, and a real AltGr key was not tried in Chrome.
* **Lumenet.exe, its tray and its releases (2026-11-22):** `publish.cmd` made `publish\Lumenet.exe` alone,
  61 MB, version 0.1.25. Started as a test copy on port 5081 (folders of its own, the box at 127.0.0.1, no
  page opened), it handed out the page from inside itself (also under /stage), the new icon, the scripts with
  their types and /api/health with 0.1.25; in Chrome the desk connected, the top bar said v0.1.25, Load listed
  the six examples and opened "6 Concert" with its 15 lights, and the page had no error. Started on 5080 while
  the desk of `run.cmd` had it, it said "Lumenet could not start. Another program uses the port of
  http://*:5080: Lumenet itself, or the desk of run.cmd. Only one desk can run on this PC at a time." and
  ended with 1 without starting its desk. A check program drove the real tray and log window: the menu Open
  Lumenet (bold), Show the log, Exit; the log window in Cascadia Mono, dark with dark scroll bars, an error in
  red with its stack under it; five lines that came while the top was read left the top in sight, three that
  came at the bottom were in sight; Esc and the close box hid the window without ending anything, and a line
  that came meanwhile was there when it was shown again; Exit ended the program. The release notes, tried in
  a copy of the repository: with a release three commits back, those three, their lines joined again and
  without Co-Authored-By. The workflow's version and test steps ran in Git's bash (198 and 475 tests). Its
  first two runs on GitHub passed the 198 tests of the page and 458 of the desk program, and failed the 17
  that drive the box simulator, which is built on a PC and is no part of the repository: the workflow now
  builds it first with `firmware\sim\build.cmd`, and a first release lists the commits since the workflow came. The
  third run passed every step in four minutes and made release v0.1.28, the latest, with `Lumenet.exe`
  (61 MB) as its only file and the three commits since the workflow came as its notes. Lumenet started a
  second time (it then only opens the page) was not tried.
* **Universes and several boxes (2026-11-23):** the backend passes 513 tests and the page 212. In the tests:
  a box with two outputs gets U1 and U2, an output beyond the project's universes and a new box send zeros,
  a change of the wiring sends the output again, boxes found on the PC's adapters in the 10.1.n.x network,
  a project of version 5 with its universes and boxes written and read back, fewer universes refused while a
  step, a light or an independent key uses them, a show file with address 600 imported as two universes.
  On a test copy with discovery off and two box simulators (ports 7000 and 7001), in Chrome: the first box
  played U1 by itself, the second was added by hand in the Boxes window as 127.0.0.1:7001 and got U2, the
  top bar said "Boxes connected: 2 of 2", U2 above the faders showed channels 1 to 16 of the second universe,
  and channel 1 (U2) at full was 255 on channel 1 of the second simulator and 0 on the first (read with
  `dmxbox get`). The page had no error, also at 390 pixels. Not yet
  tried with a real box.
* **A "+" in the stack and fades without a dip (2026-11-23):** the backend passes 526 tests and the page 215.
  In the tests: a sequence and the stack go from step to step without a dip, a channel that both steps light
  stays up through the whole fade (also in a loop and in random order), a channel step and a memory step that
  share a channel crossfade too, a hand on a fader takes it out of the fade, Pause holds the fade where it is,
  Next in the middle of a fade goes on from where the light is, and "+" adds a step right after its row through
  the hub. Not yet tried in Chrome or with a light.
* **Add and Release in the stack, and the crossfade on the page (2026-11-23):** the backend passes 543 tests
  and the page 218. In the tests, with the owner's numbers: a channel at 120 in one step and 150 in the next
  never goes below 120 and is at 150 when the new step's up time is over, in the stack and in a sequence; from
  150 to 120 it goes down in the old step's down time and stays. A step with Add comes up on top and takes
  nothing down; the next step without it takes every step that is on down, each in its own down time; a
  release takes only its step down, in its own down time, then waits; Prev from a step that adds takes that
  one down and leaves the rest; round from the last step the first starts afresh; of two steps with the same
  fader the later counts, and the earlier again when it goes. Project files keep Add and what a release
  releases through renumbering, moving, saving, loading and undo; a file without them stays version 5. The
  page shows during a stack crossfade what the desk sends (before, it showed a dip the light did not have).
  On a test copy without a box, in Chrome: a project with a scene, a special light with Add, a release of it
  and a last step; live, the scene stayed marked on under the special light, the release counted its two
  seconds down ("Taking its step down") and left the scene on; the Stage view ticked the step that adds. No
  sideways scrolling at 1920 × 1080, 1366 × 768 and on a phone of 390 pixels, and no error on the page. Not
  yet tried with a light.
* **The stack across the top of Main, double clicks on Memories, notes on Fixtures (2026-11-24):** the backend
  passes 546 tests and the page 222. In the tests: a level of a memory changed through the hub is one step of
  Undo, an empty memory gets a look with that channel, a memory with a sequence and a live stack refuse it;
  the notes of fixtures and groups go into the project file only where there is one; on the page, a double
  click on a memory's note and on a cell of the Memories view (Enter keeps, Esc does not), the notes under
  the Fixtures keys, the tabs of the Keyboard view with their three numbers, the four panels of Settings, the
  big numbers of the stack cards and the Stack key asking for the whole screen and giving it back. On a test
  copy without a box, in Chrome with the example "6 Concert": at 1920 × 1080 and 1600 × 900 the stack's keys
  stand exactly over Black out, the wheel shows the notes, the Stage view's stack and panel are equally wide
  (334 and 429 pixels) with the plan in the middle, at 1600 × 900 the list of steps scrolled by itself when
  step 7.0 came on and kept the current and the next step in sight, the cell fields lay over their cell, and
  the Stack key put the page on the whole screen and took it back. No sideways scrolling on a phone of 390
  pixels or a tablet of 820, and no error on the page. Not yet tried with a light.
* **Rate as a tempo with Tempo taps, Keyboard in Settings (2026-11-24):** the backend passes 547 tests and the
  page 225. In the tests: while Rate is lit a sequence takes one step per beat (steps of 3 s at 60 BPM: one
  second each), steps of 1 s and 3 s keep their proportions, a sequence's own speed counts the steps of a
  beat and a change of the tempo or of the speed goes on from where the sequence is; the tempo goes from 30
  to 300 BPM and is no step of Undo; taps of Tempo give the average beat of the last four, start afresh after
  a pause of two seconds and count only while Rate is lit; the Keyboard panel opens one kind at a time, none
  at first, a search opens the first kind with keys it finds, and the old address /keyboard opens Settings.
  On a test copy without a box, in Chrome: the Keyboard link is gone, the wheel shows 7 steps, four clicks on
  Tempo about 0.44 s apart (as a script clicks) gave 134 to 136 BPM, Settings showed four panels of the same
  size with none of the kinds open, Listen came back to Settings with Blackout chosen under Master; on a
  phone the tempo fader lies across the width under the keys. No error on the page. Not yet tried with a
  light or with music.
* **Art-Net, sACN and DMX USB interfaces, the Outputs window (2026-11-24):** the backend passes 634 tests and
  the page 230. In the tests: ArtDmx, ArtPoll, the ArtPollReply with its ports, the E1.31 data packet and the
  messages of the DMX USB Pro byte by byte, as the specifications have them (section 6); on 127.0.0.1 a
  pretend node gets each port's universe at its Port-Address, a change
  three times and an unchanged universe every 0.8 s, numbered frames, its name when it answers and "not
  answering" when it does not, nothing when it is a dmxbox or at a box's address; a pretend receiver gets
  sACN with the desk's name, CID and priority, a sequence per universe, three ending packets for a universe
  taken out, set to Off or at the program's end; a pretend USB interface gets the serial-number question
  before the first frame, a frame on change and every second, is missing when pulled out or held by another
  program and opens again; a box, an Art-Net node, sACN and a USB interface give the same 512 levels with a
  moving head, a limit, the master and Black out; the box's button switches the desk's Black out and the box
  lets go of its own blackout after the frame. On a test copy sending from 127.0.0.1, with a pretend node
  and receiver (a Node.js script), in Chrome: Find nodes found the node with its two ports, Add made it
  connected with its name, sACN to 127.0.0.1 said Sending, Art-Net to 192.168.7.1 was refused with the
  reason, channel 1 at full reached both as 255 and Black out as 0, Undo took sACN away and the receiver
  got three ending packets; the window at 1600 × 1500 and on a phone of 390 pixels, without sideways
  scrolling or an error on the page. **Not yet tried with a real node, receiver or USB interface**, nor with a
  broadcast or a multicast on a real network (a test desk sends from 127.0.0.1 only).
* **Simulated devices, sim.cmd (2026-11-24):** the backend passes 649 tests and the page 230. In the tests:
  an address is one simulator's, also across kinds; a device pulled out is not there for the desk; the file
  of a killed simulator is removed and its address free again; the box network looks for a simulated box
  while it runs and drops it when it is pulled out; the four box simulators answer with their channels (512,
  1024) and Art-Net names ("dmxbox", "dmxbox 2" with one output or two); the two buttons; a box pulled out
  comes back on its port; Find nodes finds the simulated node and the desk plays on it; the simulated
  receiver takes the desk's sACN and hears it end; the simulated USB interface at a port SIM is connected
  with its serial number, pulled out and plugged in again. On a test copy, four simulators started at once
  by a script, each at an address of its own: the box was found within two seconds, and its blackout button
  switched Black out on and off; Find nodes listed the node and Add played U1 on its first port; the
  receiver showed universe 1 from "Lumenet"; SIM1 was listed and connected; channel 1 at full reached all
  four as 255; the box and the interface pulled out left "Outputs connected: 2 of 3", plugged in again "4 of
  4"; Q left no file and no process behind. Not tried yet in a terminal of its own, by hand.
* **Effects (2026-11-24):** the backend passes 703 tests and the page 243. In the tests, frame by frame with
  the clock set by hand: an intensity effect is a fader that moves by itself and the higher wins, its fader
  scales the wave and its size says how deep it goes, and a light without a dimmer keeps the mix of its
  colors; a color effect takes over the color, mixes with the color of the rest by its fader, leaves a dark
  light dark, mixes white and amber as the Fixtures view does and leaves ultraviolet out, and the one
  started last takes the light; a pixel pattern paints only where it is bright and lights dark cells itself;
  a movement moves a head from where it points with its fader scaling the shape, in 16 bits on a head from
  the library, or around a center of its own that it reaches in its fade-in, and of two the one started
  last takes each axis it uses; Black out, the master, a solo and a light's limit dim the light of effects
  and leave the heads moving; an intensity effect opens a closed shutter and a color effect turns a color
  wheel; a hazer takes no part. The key fades an effect in and out in its times, the fader starts it from 0
  and stops it at 0, Clear stops them all, with Rate lit an effect runs at its speed times the tempo / 120
  without a jump, live values hold until Keep or Reset, the stack moves an effect's fader in its step times
  with Add and Release, a sequence cannot play an effect, and while the stack is live the effects cannot be
  changed but play. The places in the run (by address, from the left, from the middle, at random and the
  same every time, blocks, wings), the shapes, the cells of a bar as pixels turned with it and the patterns
  over the plan; project files of version 7 read back whole, a file without effects still version 5, a bad
  effect in a file refused with the reason, an effect key bound elsewhere kept without effects; Undo, New
  and Load; the hub. On the page: an effect made of each kind and changed in the editor, keys, faders and
  live controls, the levels the desk program reports laid over the channels, the effect keys and the row
  from Settings, and a shortcut for every new key. On a test copy without a box, in Chrome: with the example
  "6 Concert" an effect of each kind was made and started; the live speed went to 31 BPM and Reset took it
  back to 15; on the Stage view the LED bar showed bars, the front lights a white wave, and the back lights
  stayed dark under the rainbow (a color effect leaves a dark light dark); on Main the effect row and the
  effect keys of the independents showed effect 1 running, and its key there stopped it, blinking through
  the fade-out. With the example "7 Effects" the pictures of the manual: the preview of the circle, the
  PARs in a rainbow over their blue, bars on both LED bars, the stack with its effect steps, the ticks of
  Add and the release named "Effect 3 (Chase)". The top bar with nine links at 20 sizes from 360 × 780 to
  1920 × 1080: two rows of five and four up to 470 pixels, one line from 471, two lines below 1366 pixels
  (before, below 1300), nothing outside the window and no sideways scrolling; Main at 1365 × 768 under the
  bar of two lines as at 1280 × 768, every key 20 pixels or more. No error on the page. AXE was not run, as
  axe-core is not installed; the labels, the roles and the contrast of the violet were checked by hand. Not
  yet tried with a light, a moving head or an LED bar.
* **The effect key, the layouts of small screens, zoom, windows, and the outputs in Settings (2026-11-24,
  evening):** the backend passes 703 tests and the page 244. In the tests: the key of an effect moves its
  fader up in the fade-in time (half way after half of it) and down in the fade-out time, turns back from
  where it is when pressed on the way, and the UIs hear of every move; a movement around a center of its own
  goes half way there with its fader at half; on the Effects view the key of an empty number chooses it and
  sends nothing; the zoom goes from 50 % to 200 % in steps of 10 %, and the size of the lettering of before
  is passed over; a window closes with its ✕ and with a press outside it, not with a drag that began inside
  it; the Outputs panel lists the outputs of the boxes and the ports of the others, adds a node the search
  found, sACN by multicast, a USB interface and a box by its address, and says what goes out twice. On a test
  copy, in Chrome: at 1100 pixels (mobile now) the project stands at the right of the top bar, the stack's
  keys in a column beside its wheel, Edit and the Record keys at the left; at 600 the stack's keys in a row
  over the wheel; on Memories and Sequences a line between the page keys and the memory keys. At 120 % a
  window of 1600 × 900 was laid out as one of 1333 × 750 (narrow, 16 faders a row) and Main filled exactly
  900 pixels; at 80 % it showed 32 faders a row; the same drag on a fader gave the same level from 80 % to
  150 %. The Load window closed with a press beside it and with its ✕, and stayed open after a drag out of
  it; the Export window on a phone has its ✕. The key of effect 1 of "7 Effects" (1 s in and out) moved its
  fader 0, 64, 132, 199, 255 in quarter seconds, and back down; the key of effect 12, empty, offered the
  kinds. With the simulators of sim.cmd (two boxes, a node, an sACN receiver, a DMX USB Pro) the panel found
  the node and added it, sACN and SIM1, and said that U1 goes out three times; no sideways scrolling at 390
  pixels, and no error on the page. AXE was not run. Seen on the way, older than this round: at 1366 × 768,
  and below 1366 pixels where the top bar takes two lines, the channel page keys go into a second column and
  the rows of channel faders get wider than their room by up to a fader (they scroll).
* **Effects on the Stage view, the color rule, page keys in one column (2026-11-24, night):** the backend
  passes 704 tests and the page 249. In the tests: a color effect lights a dark light up to its fader (with
  0, 4, 8, 12 and 16 of 255 under it, 255, 191, 128, 64 and 16 at full) and leaves the brightness of a lit
  one, under an intensity effect it gives only the color, a color wheel turns with it; while an effect runs,
  every round of the clock carries the playback; a new movement goes around a center of its own, which a
  press on the preview moves; the Stage view shows a short flash of an effect at once and keeps it 167 ms.
  On a test copy, in Chrome, with "7 Effects" and the effect row on Main: no sideways scrolling on any view at
  1920 × 1080, 1849 × 1000, 1536 × 864, 1400 × 800, 1366 × 768, 1280 × 720, 1210 × 650, 1000 × 800,
  850 × 900 and 390 × 844, but for the Stack view's table on a small screen, which scrolls by design. At
  1366 × 768 the independents take two columns and the strips are 57.5 pixels instead of 58.7 (before, the
  rows scrolled by 19 pixels); the page keys stand in one column that scrolls. On the Effects view at 1920
  the fields end 28 pixels before the preview. The rainbow alone lit the PARs in its colors, over memory 2
  they kept its level; the beams of the heads turned with the circle, dashed while dark; the live size grew
  the preview's circle; a press on the preview put the center at 25/75, a drag at 70/30; the pulse at 120 BPM
  lit PAR 1 every 483 to 513 ms with none lost (before the Stage's fix, one lost in three seconds). Then
  every page key got the size of all keys (41.4 pixels high at 1366 × 768, as a Record key), and a page
  chosen while its key was out of sight brought the key into sight (`desk/pressed-in-sight.ts`, tested with
  the scrolling of `bringIntoBox`). The Outputs panel stands among the other panels of Settings, two
  columns wide: at 1920 × 1080 under them (934 pixels), at 1366 × 768 beside Keyboard (880), with sim.cmd's
  simulators its table never scrolls sideways but on a phone, and #outputs brings it to the top. A page
  loaded at Settings showed "Cannot send data if the connection is not in the 'Connected' State." there:
  the panel now asks the desk program once the page is connected (a test holds the page offline first). No
  error on the page. AXE was not run.
* **MIDI controllers (2026-11-25):** the backend passes 763 tests and the page 261. In the tests: the bytes
  of every kind of message and running status; 0 to 127 as 0 to 255, 14-bit pairs, the pitch bend and the
  three kinds of endless encoders; pickup at the desk's value and by passing it, and again after the desk's
  fader moved elsewhere; slots that follow the pages and let go of a key on the page it was pressed on;
  held keys let go when a device is no more used; keys sent only to the page on the PC used
  last, none without one; Learn, also of a 14-bit pair; lights that follow the lamps, blink by the desk or
  by the controller, go on other notes, are sent again after a press; motors that wait while the hand moves
  them and go back where the desk did not follow; midi.json written, read back and put aside when broken;
  every ready-made mapping a setup the desk takes; the simulated APC and X-Touch Compact against the desk's
  ports, both ways. On the page: a controller's keys as shortcuts with their locks, holds of a solo, the
  keys of the pages shown, the lamps told and only their changes, the panel with Learn, ✕, the options and
  the search, Listen, Export and Import with MIDI, and a phone that cannot. On a test copy, in Chrome, with
  the simulators of an APC mini mk2 and an X-Touch Compact in the test desk's own folder and the example
  "6 Concert": both were listed within 2 seconds and used with their ready-made mappings (169 controls); the
  APC's pads were lit as the desk's keys (memory 1 red at half, channel page 1 green at full, Play yellow
  and dim); its pad of memory 1 brought memory 1 up and the pad to full; its first fader took channel fader 1
  of the page shown over at 0 and moved it to 255, and the Compact's motorized fader 1 followed to the top
  while its first knob showed memory 1 at full; Learn gave Blackout to the Compact's first knob pressed; the
  APC pulled out showed "Not plugged in", plugged in again "In use" with its lights back. Lumenet.exe built
  single-file holds the native library of DryWetMIDI and not those of 32-bit Windows and macOS, and a small
  single-file program built the same way listed this PC's MIDI devices through it. No error on the page.
  AXE was not run. **Not yet tried with a real controller**: the lights of the two X-Touch follow darktable's
  code, as Behringer's manuals do not say, and the nanoKONTROL2's need its LED mode External. Seen on the
  way and fixed, older than this round: while the Outputs panel searched for Art-Net nodes (1.5 s when
  Settings opens, and at Search again), the hub took nothing else from that page (SignalR handles one call
  of a connection at a time), so a controller's fader of the page shown still moved the page before; the
  search answers as a stream now, which runs beside the page's calls (a test moves a fader during a
  search and has its answer within a second).
* **MIDI as a view, Listen as in Keyboard (2026-11-25):** the owner's words: MIDI is a view of its own in the
  top bar (it was a panel of Settings), Listen only shows what was picked (it started Learn), and a fader
  can be picked with a double click. The page passes 261 tests: the views with MIDI after Notes, also in a
  kept order; Listen of a key, of the master fader and of the rate fader (no Clear, no move, no tempo back to
  120 BPM, nothing learned; the line marked and its Learn focused). On a test copy, in Chrome: the top bar
  with ten links at 19 sizes from 360 × 780 to 1920 × 1080, one line from 1366 pixels (from 1366 to about
  1440 the links 4 pixels apart instead of 6, so the project's name keeps the room it had beside nine), two
  rows of five links up to 470 pixels; the MIDI view at 1920 × 1080, 1366 × 768 and 390 × 844 without
  sideways scrolling (on a phone a control's name wraps); Listen, then a double click on channel fader 3 of
  Main showed "Channel fader 3 (U1)" marked, its Learn focused. No error on the page. The other pictures of
  the manual still show the top bar with nine links. Then the owner found that no fader from 10 up could
  be picked: the check of a fader's name took one digit at its end. It takes a number of any length now;
  a test picks channel fader 12 and memory fader 10 (it fails with the old check), and in Edge 158 a
  double click picked channel faders 3, 12 and 32 and memory faders 10 and 16.
* **Sequences that play themselves like the stack (2026-11-25):** the owner's words: a sequence is "a stack
  which plays itself", with Add, Release and effect steps. The backend passes 775 tests and the page 264.
  In the tests: a step that adds comes up on top and the next without Add takes all down, each in its own
  down time; a release takes its step down in its own time and leaves the rest; a loop starts each round
  afresh without a dip where a light comes again; a step that adds over a shared channel takes it in its up
  time and gives it back at the release; at random, 30 seeds of 4 rounds each follow the stack's rules in
  that round's order; an attribute comes from the latest step that is on; releases that name themselves or
  a step that is not there are refused, from a file they take down none; version 8 written and read back,
  a plain sequence still version 5; an effect played by a sequence as strongly as its step, scaled by the
  memory's fader, its fader left at 0, the higher of the two counting, its key still working the fader, and
  stopping when its step went down or was released; the existing crossfade and timeline tests pass
  unchanged. On a test copy, in Edge headless at 1920 × 1080: a sequence of channel 1, channel 2 with Add,
  a release of step 2 and channel 3, built on the Sequences view (the release took step 2 at first, its note
  "Channel 2 (U1)"), ran with its memory fader up: step 1; steps 1 and 2 on; the release with step 1 on;
  step 3 alone; then step 1 afresh, every 2 seconds. An intensity effect in a sequence of one step lit its
  key with its fader at 0, and the Effects view said "played by a sequence"; with the memory fader down
  it was out again. No error on the page. AXE was not run. The picture of the Sequences view in the manual
  has no Add column yet.
* **Counts of the MIDI view, text that can be copied (2026-11-25):** the owner's words: the counts of "Keys
  and faders" were green even where nothing was mapped, unlike the Keyboard panel's; and "Keys and faders"
  and other texts could not be copied while "Keyboard" could, though only the keys' text needs to stay out.
  The cause of the first: the rule that dims a count of none stood before the green one in
  midi-targets.css, as specific as it, so green won (and a search's count stayed yellow at 0); the rules
  are now in the Keyboard panel's order, and its triangle turns the same way. The second: see "Text can be
  selected" above. The page passes 264 tests. On a test copy, in Edge headless at 1920 × 1080: every count
  in brackets of the MIDI view gray at (0) and green above, as the Keyboard panel's, the search's count
  yellow only above 0; a double click selected the titles "Keys and faders", "Controllers", "Keyboard",
  the channels' title and the line at the top of Memories, and nothing on a key, the head of a kind, a
  link of the top bar or a channel fader; a double click on a cell of the Memories table opened its fields
  with nothing selected. No error on the page.
* **Sounds, and player mode with a Soundcraft Ui mixer (2026-11-25):** the backend passes 840 tests and the
  page 295. On test copies (port 5081, `--Sound:Output=none`, so nothing was heard there: what sounds is the
  owner's to judge) with a pretend Ui mixer on 127.0.0.1 whose PLAYER L stood at 0.45 (-14.7 dB), in Edge
  headless: "Add all its tracks" made three sounds at -20 dB; a track at -10 dB put PLAYER at 0 and then at
  -10.0 dB; the volume of all sounds at -6 dB gave -16.0 dB; the track's level changed to -3 dB while it
  played gave -9.0 dB; MUTE muted and unmuted PLAYER; its key's fade-out of 2 s moved PLAYER down in 31
  steps, and the stop put it back at 0.45. The SOUND fader showed -12 dB half way (place 128), also lying on
  the Stack view; a track's editor shows its level. Before that, in the same way: Prev took back a step of
  example 9 and held, a double click on the wave jumped to 21.7 s, the page keys of the channels pulled with
  the mouse scrolled 120 pixels without pressing a key while a click still pressed one, Edit of the
  independents stood alone in its row over four columns, the Stage view showed the master section, the
  cards and the sound section side by side, and RECORD stood under the page keys of Memories. The owner's
  Ui16 (firmware 1.0.7548) was only connected to and listed: the desk has never played a track on it or
  moved one of its faders. No error on the page. AXE was not run.
* **One kind of sound, PLAYER L/R both ways, Settings (2026-11-25, evening):** the owner's words: the
  volume of all sounds -20 dB at first and each sound 0 dB; no music and sound effects, every sound one
  color (so one pair of outputs); MUTE and the volume of PLAYER L/R follow what is set on the mixer; on
  the Stage view the master and sound sections between the wave and the steps; no "at 255" in the steps
  of the cards; the line on the wave trembled; the Sounds view still asked for a playlist; the Sound panel
  of Settings sank to 26 pixels at 2354 pixels wide and was to go under the views; no sentence about the
  autosave; labels beside their fields; the effect editor without its own Copy and Del; the generator of
  the example sounds into the repository. The backend passes 843 tests and the page 295. On a test copy
  with the pretend mixer (PLAYER at 0.45, -14.7 dB), which passes a change of one client to the others as
  the real one does, in Edge headless: player mode on made the volume -14.7 dB; a second client putting
  PLAYER L at -25 dB made it -25 dB, the SOUND readout on Main too, and its mute lit MUTE, unmuted unlit
  it; the Sounds view offered the three tracks of the playlist of Settings, and the one picked became a
  sound at 0 dB without a category; the Stage view stood keys, cards, wave, master, sound, steps; over 180
  frames of a playing track the line on the wave never went back (it moved from x 33 to 58). Settings at
  2354 pixels: five panels in a row, the Sound part under the views; at 1920 the Outputs panel went on
  under the others, 954 pixels high (before: 26), the panels scrolling down to it; at 2354 and 1400 every
  label beside its field. The generator made the six files of the examples byte for byte. No error on the
  page. AXE was not run. Then, with the owner's word, on the owner's Ui16 (firmware 1.0.7548) from the test
  copy: PLAYER L/R stood at -30.3 dB, and player mode on made that the volume; a track of All tracks at its
  own -9.7 dB played at -40.0 dB on PLAYER L/R; the volume 3 dB down gave -43.1 dB; a second client putting
  PLAYER L/R at -46 dB made the volume -36.3 dB, its mute lit MUTE and its unmute put it out; after the
  track PLAYER L/R stood at the volume, -36.3 dB. Then PLAYER L/R, their mute and the player's play mode
  were put back as they were, and a new connection read them so. Then the owner heard, at the end of a
  fade-out, up to half a second of the track at full level: the desk put PLAYER L/R back up at once after
  MEDIA_STOP, while the player sounded on. Now they wait at the bottom until it is quiet. A test does a
  fade-out that ends in a stop and a track started right after a stop; the backend passes 844 tests. On the
  test copy with the pretend mixer, a key's fade-out of 1.5 s took PLAYER L down in 25 moves to the bottom at
  1550 ms, MEDIA_STOP went at 1550 ms, and PLAYER came back at the volume at 3037 ms. Not yet heard on the
  real mixer.
* **No player mode; Find; the outputs only where there is a choice (2026-11-25, night):** the owner's words:
  why can the normal music not play in player mode; avoid that setting; while the mixer is connected just
  offer its tracks on the Sounds view (and nothing of it before); find the IP by itself, typing still
  possible; what does "On outputs 1-2" mean; no sentence under the sound editor. Now each sound plays where
  it belongs, files and tracks side by side; the Sounds view offers the mixer's tracks only while it
  answers (every track, or those of the playlist of Settings); the outputs show only for a device of more
  than two ("1 and 2 (of 4)"); the key Find. The backend passes 845 tests and the page 295. On a test copy
  with the pretend mixer, in Edge headless: no field for tracks without the mixer, five tracks of All
  tracks with it, the one picked became sound 20 (playlist "~all~"), and sound 1 of example 8 (a file) and
  sound 20 (a track) played together; Settings showed no switch of a mode, no outputs for two, and Find.
  Find on this PC took 0.9 s and found the owner's Ui16 ("ui16, firmware 1.0.7548-ui16") and nothing else,
  asking it only what it is. No error on the page.
* **Folders, the contract of the hub, the usual words and keys, the cue sheet and cues at moments of sounds
  (2026-11-26):** the owner's words: the files in folders; generated types; a linter; split the biggest
  files; words a user of other software feels at home with (GO and cues); default keys as other software
  has them, with a way back to them; the first-run setup; the printable cue sheet; the timeline (cues at
  sound times); OSC with the names of MIDI. The page has a folder per feature and the desk program a
  namespace per folder; ESLint passes; `hub-contract.ts` is written by the tests. The backend passes 879
  tests and the page 306. On a test copy, in Edge headless: a fresh device got the window of the setups; the cue sheet of example 9 printed black on white (the corner of the PDF 255, 255, 255). With
  example 9 and moments of 2.5 s and 5 s of "Calm night" on cues 2.0 and 3.0, the stack went to 2.0 and
  to 3.0 by itself as the sound reached them; the wave showed both marks, the Current card said "The stack
  waits for 0:02.50 of Calm night, or GO.", Now took 0:01.22 while the sound played, and "9:99" was
  refused. OSC switched on in the MIDI view (port 9123, the copy bound to 127.0.0.1): messages sent with
  Node moved the master to 128 and channel 3 to 200, pressed and let go memory key 2, and a slip
  (`/lumenet/stack/ply`) was listed as "The desk has no key"; of five messages sent at once at the start
  only the first came, the others were dropped while Windows held the first packet of the new flow (with a
  pause after the first, all came). No error on the page. Not yet used by the owner, nor with QLab or
  TouchOSC.
* **Shorter texts, Notes off at first, the independents without a jump, the examples again (2026-11-26,
  afternoon):** the owner's words: take out the long texts of the Stack view, the colors and the keyboard,
  shorten two others, a better key for the usual shortcuts, Notes unticked at first in every setup, the IND
  section that is drawn in one column first and then jumps, and a new example with the new features, the
  others gone through and named better. ↺ beside the title of Keyboard gives the usual shortcuts; Notes is
  left out of the top bar at first; `lmKeyColumns` sets its columns before the browser paints. Measured
  in Edge headless on a test copy, frame by frame after each paint, with 64 independent keys: before, Main
  showed the section one column and 69 pixels wide and then four columns and 229 pixels; now four columns
  from the first frame, also after going back to Main, and no error. The examples have new names (1 Looks
  and cues, 2 Chases and sequences, 3 LED lights and groups, 4 Moving heads, 5 A whole theatre show, 6 A
  whole concert, 7 Effects, 8 Playing sounds, 9 Light and sound cues) and notes in the words of now (GO,
  Back, cues, Rate as a tempo, decibels, the Sound part of Settings), saved by the desk itself; the new
  "10 Cues on the music" has its cues at moments of "Puppet dance". All ten were opened and played on the
  test copy; with example 10 its cues followed the music when it was sent on to 0:08, 0:16, 0:26, 0:27,
  0:28 and 0:36. That check found a fault of the morning's timeline: Next or GO ahead of the music was
  undone at the next round (see Cues at moments of sounds); fixed, with tests. The backend passes 883 tests
  and the page 306. Not yet used by the owner.
* **Settings in tabs, one ZIP for Export, backups and updates (2026-11-26, evening):** the owner's words:
  Settings in tabs (General, LAN, Sound, Colors, Keyboard, Outputs, Backup, About), several parts
  exported into one ZIP that Import lists, backups to Google Drive, Lumenet updated from Lumenet, and the
  firmware of the outputs. The owner chose a folder that Drive syncs (no Google login), always one ZIP, and a
  check only when About opens; the update of the firmware was dropped (the PIC32 needs a programmer), and its
  version is shown in the Outputs tab already. The backend passes 899 tests and the page 311. On a test
  copy in Edge headless: the eight tabs, each named in the address; a folder that is no whole path was
  refused; Back up now wrote "Lumenet backup - 8 Playing sounds - <time>.zip" with the five parts and the
  sounds; Export of example 8 gave one ZIP of 1.4 MB, which Import listed (MIDI "not in this file") and took
  the keyboard from; the backup listed all five parts in Import; About asked the real GitHub (the repository
  given on the command line, as a release carries it) and showed 0.1.42 with its notes, and that the desk of
  run.cmd runs from the source code; nothing scrolled sideways at 390 pixels; no error on the page. **The
  update itself (download, swap and restart of Lumenet.exe) has not run**: Lumenet.exe is not started on this
  PC, and the first release with it can only update to the one after it. Google Drive for desktop is not on
  this PC, so its folder was neither found nor used.
* **Pause for sounds, muted cues, sounds changed while live (2026-11-26, night):** the owner's words: no
  output added twice, the time where the pointer is on the wave, Pause that holds the sound too, a Mute box
  for cues of sounds (played, but not heard), and the level, pan, speed, pitch, echo and reverb of a sound
  changed while the stack is live ("Others can stay readonly"). The backend passes 908 tests and the page
  316. On a test copy in Edge headless with example 9: a Mute box on each of the 7 cues of sounds, the box
  of cue 1.1 muted it at the desk, and it switched while live too; while live the editor had those six
  open and the rest locked, and a level typed there reached the desk (-3 to -9.5 dB); the pointer on the
  wave showed 11.3 s. Pause was not heard: the test copy plays no sound, and the owner's mixer is not
  played without asking (MEDIA_PAUSE untried). Then, at the owner's word, the room size and the repeats of
  the echo change while live as well, and Stack off stops the sound of a muted cue (it had played on
  silent, its fader up, until it stopped); the backend then passes 910 tests.
* **dmxbox 2 on paper (2026-11-23):** both versions (two outputs and one) are drawn from their `circuit.py`,
  and each drawing passed its check against it: the schematic, the breadboard plan, the perfboard plan (38 and
  26 insulated wires, with SW1 at the cut left edge and the holes around the four screws kept empty;
  `--selftest` noticed all ten planted mistakes in both) and the EAGLE files, which were read back and compared
  with the net list (those of the Pico box too); none of them has been opened in EAGLE or KiCad. The firmware
  builds with XC32 v6.00 without a warning in both versions. The 3D box was rendered from the EAGLE board; in
  it the ends of SW1's keys lie level with the floor of the pocket in the left wall. SW1's sizes are APEM's
  DPL-08 (ONPOW's own drawing was not to be had). Nothing of dmxbox 2 has been built or run on hardware.
* **Show files of a real console (2026-11-19):** 30 show files that ETC SmartFades wrote (software 3.0.1 and
  3.0.2) went through the import. The first version read them wrongly: their "FOLLOWON 0" (no wait) as a
  follow at once, their patch the wrong way round, and it lost their labels. With the SmartFade's dialect
  (see Import) all 29 files that hold a show import without a line that could not be read; the 30th holds
  none and is refused with a message. Checked by hand in the results: the memories with their labels, the
  stack steps on the memories they play, waits of 50 s and 1:30 and a run of point cues, sequences with the
  same memory twice, labels with "Č", the independents. Each of the 29 also went into a desk and came back
  whole from a project file. The backend passes 377 tests, the page 75.
* **Templates, random order and speed (2026-11-19):** the backend passes 315 tests and the page 69. On a
  test copy without a box a Fire template on channels 1 and 2 was made and run: the two channels flickered
  each on its own (about 20 different levels each in 2 seconds), the running step was marked in the table
  in random order too, and the speed fader dragged with the mouse gave 5.80× and 0.50× without restarting
  the sequence. Not yet used by the owner, and not with a light.
* **Independents with memory keys (2026-11-19):** the backend passes 306 tests and the page 59. On a test copy
  without a box the new main layout (master and record in one column, the twenty independents at the right
  edge) and the notes under the memory keys of the Memories and Sequences views were looked at in Chrome at
  five window sizes, from 390 × 844 to 1920 × 1080: every key in its section, nothing out of the window.
  Not yet used by the owner.
* **LAN (2026-11-19):** the backend passes 303 tests and the page 55. The tests play a phone over this PC's
  own connection: refused while LAN is off, asked for the password, let in with the cookie (and not with the
  password as a cookie), cut off when LAN goes off, stopped after 5 wrong passwords, and all devices stopped
  after 20. On a test copy that listened on this PC only, the LAN key, the
  line with the address and the password, and the built page handed out by the backend (also under /stack,
  at phone size) were looked at in Chrome. **Not yet tried with a real phone**, and the Windows firewall
  question for `DmxBox.Server` has not been answered yet.
* **PIO program:** unchanged from the first version. That light accepts its signal; the timing has not been
  looked at with an oscilloscope or a DMX tester.
* **Not done yet:** more than one light or a long cable, the LED states, a preset surviving a power cycle on
  the real Pico, the two buttons on the perfboard, and any other computer (Windows 10, macOS, Linux, tablets).
  Next: check the LED, the buttons, and that a preset is still there after unplugging.
