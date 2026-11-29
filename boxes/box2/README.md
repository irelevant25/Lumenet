# Box 2: dmxbox 2, the small RP2040 box

An RP2040 with one USB-C socket, one DMX output with RDM and the box-number switch: box 3 without the hub and the
other two USB-C sockets. Every part sits on the top side, and JLCPCB solders them all. Not built yet.
Until 2026-11-29 it was called dmxbox 3.

| File or folder | What |
|---|---|
| [BOM.md](BOM.md) | What to order and buy, the case and putting the box together |
| `jlcpcb/` | The Gerber ZIP, the BOM and the placement file for JLCPCB |
| `dmxbox2_schematic.pdf`, `dmxbox2_assembly.pdf`, `dmxbox2_copper.pdf` | The drawings |
| `case_print/` | The case printed in PETG: STL files for the slicer |
| `3d/` | The Blender model and the pictures |
| `firmware/` | `box.h` and `dmxbox2.h` make the shared RP2040 firmware box 2's; `build.cmd` builds `dmxbox2.uf2`, `flash.cmd` puts it onto a box |
| `dmxbox2.kicad_*`, `dmxbox2.pretty/` | The KiCad project, made by the scripts |
| `scripts/` | Make the board, the drawings, the pictures and the case from `circuit.py`, with the scripts all boxes share (`boxes/scripts`) |
