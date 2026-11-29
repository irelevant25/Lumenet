Lumenet for Linux
=================

The lighting desk Lumenet, for a Raspberry Pi with Raspberry Pi OS (64-bit) or another 64-bit Linux
with systemd. Phones, tablets and PCs in the same network use it in their browser.

Install it, or put this version in place of an older one:

    sudo ./install.sh

With the desk full screen on the computer's own screen as well (it installs Chromium):

    sudo ./install.sh --screen

Take it away again (the shows, settings and sounds stay in /var/lib/lumenet):

    sudo ./install.sh --remove

At its end the script says the addresses of the desk (http://<address>:5080) and the LAN password.
LAN is on from the start; only a page on this computer itself, on its own screen, switches it off or
changes the password. What the desk writes to its log: journalctl -u lumenet

The manual (MANUAL.md) and everything else: the repository's page on GitHub.
