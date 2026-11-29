#!/bin/sh
# Installs Lumenet from the folder this script is in (the unpacked lumenet-linux-arm64.tar.gz or
# lumenet-linux-x64.tar.gz) on Raspberry Pi OS (64-bit) or another Linux with systemd, or puts a newer
# version in place of the one there is:
#
#   sudo ./install.sh            the desk as a service that starts with the computer, LAN on
#   sudo ./install.sh --screen   and the desk full screen on the computer's own screen (Chromium)
#   sudo ./install.sh --remove   takes Lumenet away again; the shows, settings and sounds stay
#
# The program goes to /opt/lumenet, the shows, settings and sounds to /var/lib/lumenet, the home of the
# user "lumenet" the service runs as. Phones, tablets and PCs in the network open the desk at port 5080
# with the LAN password, which this script says at its end.

set -eu

here=$(cd "$(dirname "$0")" && pwd)
target=/opt/lumenet
data=/var/lib/lumenet
units=/etc/systemd/system
screen_bin=/usr/lib/lumenet-screen
autostart=/etc/xdg/autostart/lumenet-screen.desktop
password_file=$data/.local/share/Lumenet/lan-password.txt
page=http://localhost:5080

say() { printf '[lumenet] %s\n' "$*"; }
fail() { printf '[lumenet] %s\n' "$*" >&2; exit 1; }

screen=no
mode=install
for arg in "$@"; do
    case "$arg" in
        --screen) screen=yes ;;
        --remove) mode=remove ;;
        -h|--help) sed -n '2,13p' "$0"; exit 0 ;;
        *) fail "Not known: $arg. It takes --screen or --remove." ;;
    esac
done

[ "$(id -u)" -eq 0 ] || fail "It needs root: sudo ./install.sh"
command -v systemctl >/dev/null 2>&1 || fail "This Linux has no systemd, which keeps Lumenet running."

# ---- taking it away ----

if [ "$mode" = remove ]; then
    for unit in lumenet-screen.service lumenet.service; do
        systemctl disable --now "$unit" >/dev/null 2>&1 || true
        rm -f "$units/$unit"
    done
    systemctl daemon-reload
    rm -rf "$target" "$screen_bin"
    rm -f "$autostart"
    say "Lumenet is gone. The shows, settings and sounds stay in $data; delete it to have them gone too."
    exit 0
fi

# ---- the program ----

[ -x "$here/lumenet" ] || [ -f "$here/lumenet" ] || fail "There is no program \"lumenet\" beside this script: run it in the unpacked folder."
built_for=$(cat "$here/arch" 2>/dev/null || echo unknown)
case "$(uname -m)" in
    aarch64|arm64) machine=arm64 ;;
    x86_64|amd64) machine=x64 ;;
    *) machine=$(uname -m) ;;
esac
if [ "$built_for" != "$machine" ]; then
    case "$machine" in
        armv6l|armv7l) fail "Lumenet needs a 64-bit Linux: Raspberry Pi OS (64-bit) on a Raspberry Pi 3, 4 or 5." ;;
        *) fail "This is Lumenet for $built_for, and this computer is $machine: take lumenet-linux-$machine.tar.gz." ;;
    esac
fi

# What the desk needs from the system and Raspberry Pi OS has: OpenSSL (.NET), the certificates of the web
# (the updates of the About tab), and ALSA's library (sounds, sound to light, MIDI). A smaller Debian may lack
# them. Debian 13 and Ubuntu 24.04 name two of the packages with "t64".
needed=""
if ! ldconfig -p 2>/dev/null | grep -q 'libssl\.so\.3'; then
    needed="libssl"
fi
if [ ! -e /etc/ssl/certs/ca-certificates.crt ]; then
    needed="$needed ca-certificates"
fi
if ! ldconfig -p 2>/dev/null | grep -q 'libasound\.so\.2'; then
    needed="$needed alsa"
fi
if [ -n "$needed" ]; then
    command -v apt-get >/dev/null 2>&1 || fail "Lumenet needs OpenSSL 3, ca-certificates and ALSA (libasound2); install them first."
    say "Installing what the desk needs:$needed..."
    apt-get update -qq
    case "$needed" in
        *libssl*) apt-get install -y -qq --no-install-recommends libssl3t64 >/dev/null 2>&1 \
            || apt-get install -y -qq --no-install-recommends libssl3 >/dev/null ;;
    esac
    case "$needed" in
        *ca-certificates*) apt-get install -y -qq --no-install-recommends ca-certificates >/dev/null ;;
    esac
    case "$needed" in
        *alsa*) apt-get install -y -qq --no-install-recommends libasound2t64 >/dev/null 2>&1 \
            || apt-get install -y -qq --no-install-recommends libasound2 >/dev/null ;;
    esac
fi

# The user the desk runs as, at home in the folder of the shows: sound cards and MIDI ports (audio),
# USB DMX interfaces (dialout).
if ! id -u lumenet >/dev/null 2>&1; then
    useradd --system --home-dir "$data" --create-home --shell /usr/sbin/nologin --comment "Lumenet lighting desk" lumenet
    say "Made the user lumenet, at home in $data."
fi
for group in audio dialout; do
    if getent group "$group" >/dev/null 2>&1; then
        usermod -aG "$group" lumenet
    fi
done
mkdir -p "$data"
chown lumenet:lumenet "$data"

systemctl stop lumenet.service >/dev/null 2>&1 || true
if [ "$here" != "$target" ]; then
    rm -rf "$target.new"
    mkdir -p "$target.new"
    cp -R "$here/." "$target.new/"
    rm -rf "$target"
    mv "$target.new" "$target"
fi
chmod 0755 "$target/lumenet" "$target/install.sh"
install -m 0644 "$target/lumenet.service" "$units/lumenet.service"
systemctl daemon-reload
systemctl enable --quiet lumenet.service
systemctl start lumenet.service
say "Lumenet $(cat "$target/version" 2>/dev/null || echo) is in $target and runs as a service."

# ---- the screen ----

if [ "$screen" = yes ]; then
    command -v apt-get >/dev/null 2>&1 || fail "The screen needs apt-get (Raspberry Pi OS, Debian, Ubuntu)."
    if systemctl is-enabled display-manager.service >/dev/null 2>&1; then
        desktop=yes
    else
        desktop=no
    fi

    say "Installing the browser for the screen (this takes a while the first time)..."
    apt-get update -qq
    if [ "$desktop" = no ]; then
        apt-get install -y -qq --no-install-recommends cage >/dev/null
    fi
    apt-get install -y -qq --no-install-recommends chromium-browser >/dev/null 2>&1 \
        || apt-get install -y -qq --no-install-recommends chromium >/dev/null
    browser=$(command -v chromium-browser || command -v chromium || true)
    [ -n "$browser" ] || fail "No Chromium could be installed."

    if [ "$desktop" = yes ]; then
        # A desktop: the browser full screen as the desktop starts, for whoever logs in.
        mkdir -p "$(dirname "$autostart")"
        cat > "$autostart" <<EOF
[Desktop Entry]
Type=Application
Name=Lumenet
Comment=The Lumenet desk, full screen
Exec=$browser --kiosk --noerrdialogs --disable-infobars --no-first-run --disable-session-crashed-bubble --password-store=basic --app=$page
X-GNOME-Autostart-enabled=true
EOF
        say "The desk opens full screen when the desktop starts (after the next start of the computer)."
    else
        # No desktop: cage on tty1 shows the browser alone, as a user of its own.
        if ! id -u lumenet-screen >/dev/null 2>&1; then
            useradd --system --create-home --home-dir /var/lib/lumenet-screen --shell /usr/sbin/nologin --comment "Lumenet on the screen" lumenet-screen
        fi
        for group in video render input audio; do
            if getent group "$group" >/dev/null 2>&1; then
                usermod -aG "$group" lumenet-screen
            fi
        done
        mkdir -p "$screen_bin"
        printf '#!/bin/sh\nexec %s "$@"\n' "$browser" > "$screen_bin/browser"
        chmod 0755 "$screen_bin/browser"
        install -m 0644 "$target/lumenet-screen.service" "$units/lumenet-screen.service"
        systemctl daemon-reload
        systemctl enable --quiet lumenet-screen.service
        if systemctl start lumenet-screen.service >/dev/null 2>&1 && systemctl is-active --quiet lumenet-screen.service; then
            say "The desk is on the screen."
        else
            say "No screen is connected now: the desk shows on one connected when the computer starts."
        fi
    fi
fi

# ---- how to reach it ----

say "Waiting for the desk..."
answers() {
    if command -v curl >/dev/null 2>&1; then
        curl -fs -o /dev/null "$page/api/health" 2>/dev/null
    elif command -v wget >/dev/null 2>&1; then
        wget -q -O /dev/null "$page/api/health" 2>/dev/null
    else
        # neither: the service runs, and its password file is there
        systemctl is-active --quiet lumenet.service && [ -s "$password_file" ]
    fi
}
tries=0
until answers; do
    tries=$((tries + 1))
    if [ "$tries" -ge 60 ]; then
        fail "The desk did not answer within a minute: journalctl -u lumenet says why."
    fi
    sleep 1
done

password=$(head -n 1 "$password_file" 2>/dev/null || true)
say "The desk runs. In this network, open it on a phone, tablet or PC:"
for address in $(hostname -I 2>/dev/null || true); do
    case "$address" in
        *:*) ;;   # IPv6: the IPv4 addresses are easier to type
        192.168.7.*|10.1.*) ;;   # the cable of a dmxbox
        *) say "    http://$address:5080" ;;
    esac
done
if [ -n "$password" ]; then
    say "LAN password: $password (the LAN key of a page on this computer changes it)"
fi
