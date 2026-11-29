// dmxbox 3: one DMX output with RDM, a USB hub for a chain of boxes, the
// switch for its number: box 4 without DMX IN and MIDI. What sets it apart from
// the other boxes for the shared RP2040 firmware (firmware/rp2040, whose
// config.h includes this file). Numbers only, so the simulator (firmware/sim)
// and the tests (firmware/test) use it too.
#pragma once

#define BOX_MODEL  3            // PING tells the desk which box it is
#define BOX_NAME   "dmxbox 3"   // Art-Net's short name and the USB product name
#define BOX_ABOUT  "dmxbox 3 - RP2040 USB Art-Net node with RDM and a USB hub"   // Art-Net's long name

#define BOX_MIDI   0            // no MIDI sockets and no USB MIDI port
#define BOX_CHAIN  1            // a USB hub with an OUT socket for the next box
#define BOX_DMX_IN 0            // no DMX input

// The box sits behind the hub chip on its own board. A hub port may give a
// device 100 mA when the hub takes its own power from the cable; asking for
// more, the computer would refuse the box. What the board really draws (hub,
// RP2040, DMX side: about 200 mA) is the hub's business, see BOM.md.
#define USB_MAX_POWER_MA 100

// ---------------------------------------------------------------- pins
// GPIO numbers of the RP2040; scripts/circuit.py has the same list (box 4's,
// without MIDI and DMX IN).
#define PIN_OUT_EN    0         // high = 5 V on the OUT socket, for the next box
#define PIN_LED_USB   1         // green: a computer uses the box
#define PIN_LED_DMX   2         // yellow: DMX goes out, flickers with lighting data
#define PIN_LED_MIDI  3         // red: RDM traffic
#define PIN_LOG_TX    12        // UART0 TX: the log, 250000 baud, on the service pads J7 (pin 6)
#define PIN_DMX_RX    13        // UART0 RX: RDM answers, 250000 baud
#define PIN_DMX_TX    14        // PIO: DMX and RDM out. Low = optocoupler LED on = line low.
#define PIN_DMX_DE    15        // low = listen (RDM), high = send; the line sends while the RP2040 is off
#define PIN_BOX_N1    18        // SW1 switch 1 to 8: GPIO 18 to 25, ON = low
#define PIN_CC1       26        // ADC0: CC1 of the OUT socket
#define PIN_CC2       27        // ADC1: CC2 of the OUT socket
#define PIN_VSENSE    28        // ADC2: half the supply voltage
#define VSENSE_DIVIDER 2        // R14 and R15 halve it
