#!/usr/bin/env bash
# Installs (or updates) a published build as systemd services on the mini PC.
# Usage: sudo deploy/install.sh out/linux-x64 [user]
# The user (default: whoever ran sudo) owns the services and gets USB/serial access.
set -euo pipefail
SRC="${1:?usage: sudo deploy/install.sh <publish dir> [user]}"
NOVA_USER="${2:-${SUDO_USER:-$USER}}"
HERE="$(cd "$(dirname "$0")" && pwd)"

if [ ! -x "$SRC/Nova.Server" ] && [ ! -f "$SRC/Nova.Server" ]; then
  echo "No Nova.Server in $SRC. Run deploy/publish.sh first." >&2
  exit 1
fi
# Your own INDI server (Nova__IndiExternal=true, set by "nova setup --own-indi") needs no indiserver here.
is_set() { grep -qsiE "^$1=(true|1|yes)[[:space:]]*$" /etc/nova/nova.env; }
own_indi=no
is_set Nova__IndiExternal && own_indi=yes
# Your own PHD2 (nova setup --own-phd2), and a computer set up its own way (nova setup --minimal): Avahi and the
# firewall are left alone.
own_phd2=no
is_set Nova__Phd2External && own_phd2=yes
minimal=no
is_set Nova__Minimal && minimal=yes
if [ "$own_indi" = no ] && ! command -v indiserver >/dev/null; then
  echo "indiserver not found. Install INDI first: setup.sh does it (or on Arch: sudo pacman -S libindi)." >&2
  exit 1
fi

# Run from NOVA's own terminal (Activity tab), this script is part of nova.service, so stopping NOVA below would stop
# it too, half way. Then it copies the build somewhere safe and carries on as a job of its own, which survives NOVA
# and the terminal stopping; the page comes back when NOVA restarts.
if [ -z "${NOVA_INSTALL_DETACHED:-}" ] && grep -qs 'nova\.service' /proc/self/cgroup; then
  stage="$(mktemp -d /var/tmp/nova-install.XXXXXX)"
  cp -r "$SRC" "$stage/app"
  cp -r "$HERE" "$stage/deploy"
  unit="nova-install-$(date +%s)"
  systemd-run --unit "$unit" --collect --quiet --setenv=NOVA_INSTALL_DETACHED=1     bash -c "'$stage/deploy/install.sh' '$stage/app' '$NOVA_USER'; rm -rf '$stage'"
  echo "Installing in the background (job $unit), because NOVA's terminal stops along with NOVA."
  echo "NOVA restarts in a minute or so: reload the page then. To follow it: journalctl -fu $unit"
  exit 0
fi

# A running executable can't be overwritten ("Text file busy"), so stop it for updates.
if systemctl is-active --quiet nova.service; then
  systemctl stop nova.service
fi

install -d /opt/nova
# A release carries a VERSION file; a build made here doesn't, so don't leave an older release's behind.
rm -f /opt/nova/VERSION
cp -r "$SRC"/. /opt/nova/
chmod +x /opt/nova/Nova.Server
install -m 755 "$HERE/indiserver-start.sh" /opt/nova/indiserver-start.sh
install -m 755 "$HERE/nova-screen.sh" /opt/nova/nova-screen.sh
install -m 644 "$HERE/openbox-rc.xml" /opt/nova/openbox-rc.xml
install -m 755 "$HERE/nova-wm.sh" /opt/nova/nova-wm.sh
# The Wi-Fi hotspot's root helper (run by nova-hotspot.service only), root-owned so NOVA can't change it.
install -m 755 "$HERE/nova-hotspot.sh" /opt/nova/nova-hotspot.sh
# Keeps <hostname>.local: sets Avahi's name back if it renames itself "<hostname>-2" (nova-mdns.timer, as root).
install -m 755 "$HERE/nova-mdns.sh" /opt/nova/nova-mdns.sh
install -d /opt/nova/icewm
install -m 644 "$HERE"/icewm/* /opt/nova/icewm/
# The maintenance scripts and the "nova" command (nova update, nova doctor, ...), so they work without a copy of the
# source. install(1) replaces files rather than writing into them, so a running "nova update" isn't disturbed.
install -d /opt/nova/scripts
for script in update.sh doctor.sh setup.sh uninstall.sh indi-units.sh phd2-units.sh; do
  install -m 755 "$HERE/$script" "/opt/nova/scripts/$script"
done
install -D -m 755 "$HERE/nova" /usr/local/bin/nova

# Config lives outside /opt/nova so updates never overwrite it.
install -d /etc/nova
[ -f /etc/nova/indi.env ] || install -m 644 "$HERE/indi.env" /etc/nova/indi.env
# NOVA saves the driver choice here (Equipment → Drivers…), so it owns this one file.
chown "$NOVA_USER" /etc/nova/indi.env
[ -f /etc/nova/nova.env ] || install -m 644 "$HERE/nova.env" /etc/nova/nova.env
# The hotspot's name and password, which NOVA writes (set on its page) and the hotspot's helper reads: NOVA's alone.
[ -f /etc/nova/hotspot.conf ] || install -m 600 /dev/null /etc/nova/hotspot.conf
chown "$NOVA_USER" /etc/nova/hotspot.conf
# A phd2.service that isn't NOVA's means you run PHD2 yourself: NOVA uses it as it is (nova setup --nova-phd2 changes that).
if [ "$own_phd2" = no ] && [ -f /etc/systemd/system/phd2.service ] && ! grep -q NOVA /etc/systemd/system/phd2.service; then
  own_phd2=yes
  sed -i '/^Nova__Phd2External=/d' /etc/nova/nova.env
  echo "Nova__Phd2External=true" >> /etc/nova/nova.env
fi
chmod 600 /etc/nova/hotspot.conf

# Every service is kept in /opt/nova/units; the ones used here go to systemd. indiserver.service is
# an everyday name: one that's yours is left alone when you run INDI yourself, and kept as a copy otherwise.
install -d /opt/nova/units
for unit in indiserver nova nova-display nova-wm phd2 nova-screen nova-hotspot nova-mdns nova-update@; do
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/$unit.service" > "/opt/nova/units/$unit.service"
  case "$unit" in
    indiserver) [ "$own_indi" = yes ] && continue ;;
    phd2|nova-display|nova-wm|nova-screen) [ "$own_phd2" = yes ] && continue ;;
    nova-mdns) [ "$minimal" = yes ] && continue ;;
  esac
  target="/etc/systemd/system/$unit.service"
  if [ -f "$target" ] && [ "$unit" = indiserver ] && ! grep -q NOVA "$target"; then
    cp -L "$target" "$target.before-nova"
    echo "$unit.service was there already: kept as $target.before-nova. To run it yourself: nova setup --own-indi"
  fi
  rm -f "$target"
  cp "/opt/nova/units/$unit.service" "$target"
done

# Serial mounts and focusers need the serial group (uucp on Arch, dialout on Debian/Ubuntu); a webcam (the Webcam
# view) needs video; a ZWO mount over Bluetooth, bluetooth (where BlueZ keeps itself to that group); reading the
# kernel and service logs (spotting failing USB devices, the diagnostics zip), systemd-journal.
for group in uucp dialout video bluetooth systemd-journal; do
  if getent group "$group" >/dev/null; then
    usermod -aG "$group" "$NOVA_USER"
  fi
done

# Let NOVA restart and shut down the mini PC from its web page, set its clock (from the browser's device, when there's
# no internet), and mount and eject USB drives to save frames to (and nothing more), through polkit.
if [ -d /etc/polkit-1/rules.d ]; then
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/nova-power.rules" > /etc/polkit-1/rules.d/49-nova-power.rules
  chmod 644 /etc/polkit-1/rules.d/49-nova-power.rules
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/nova-clock.rules" > /etc/polkit-1/rules.d/49-nova-clock.rules
  chmod 644 /etc/polkit-1/rules.d/49-nova-clock.rules
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/nova-storage.rules" > /etc/polkit-1/rules.d/49-nova-storage.rules
  chmod 644 /etc/polkit-1/rules.d/49-nova-storage.rules
  # Install a release from its page (nova-update@vX.Y.Z.service, running the root-owned update.sh), nothing else.
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/nova-update.rules" > /etc/polkit-1/rules.d/49-nova-update.rules
  chmod 644 /etc/polkit-1/rules.d/49-nova-update.rules
  # And start and stop its Wi-Fi hotspot (nova-hotspot.service), no other service.
  sed "s/NOVA_USER/$NOVA_USER/" "$HERE/nova-hotspot.rules" > /etc/polkit-1/rules.d/49-nova-hotspot.rules
  chmod 644 /etc/polkit-1/rules.d/49-nova-hotspot.rules
else
  echo "polkit isn't installed, so NOVA can't restart or shut down the mini PC. To allow it, install polkit (Arch: polkit, Debian/Ubuntu: polkitd), then run this again."
fi

install -m 644 "$HERE/nova-mdns.timer" /opt/nova/units/nova-mdns.timer
[ "$minimal" = yes ] || install -m 644 "$HERE/nova-mdns.timer" /etc/systemd/system/nova-mdns.timer
systemctl daemon-reload
systemctl enable nova.service
if [ "$minimal" = no ] && systemctl list-unit-files avahi-daemon.service >/dev/null 2>&1; then systemctl enable --now nova-mdns.timer >/dev/null 2>&1 || true; fi
# NOVA's own INDI server, or none when your own runs the drivers (nova.env's Nova__IndiExternal).
bash "$HERE/indi-units.sh"
if [ "$own_indi" = no ]; then systemctl restart indiserver.service; fi
systemctl restart nova.service
[ "$own_indi" = yes ] && echo "INDI: your own server, at $(sed -n 's/^Nova__IndiHost=//p' /etc/nova/nova.env | tail -1):$(sed -n 's/^Nova__IndiPort=//p' /etc/nova/nova.env | tail -1) (NOVA's is off)"

# Headless PHD2 (optional), or none when you run PHD2 yourself (nova.env's Nova__Phd2External).
bash "$HERE/phd2-units.sh"
[ "$own_phd2" = yes ] && echo "PHD2: yours (NOVA connects to it, and doesn't start it)"

# A firewall that blocks incoming connections (Omarchy turns ufw on) keeps browsers out: let NOVA's ports in.
# 5000 the web page, 10001 Stellarium's telescope link, 5353/udp mDNS so <name>.local resolves.
if [ "$minimal" = yes ]; then
  echo "Firewall: left as it is. If you have one on, let in TCP 5000 (NOVA's page) and 10001 (Stellarium, if you use it)."
elif command -v ufw >/dev/null && ufw status 2>/dev/null | grep -q '^Status: active'; then
  ufw allow 5000/tcp comment 'NOVA' >/dev/null
  ufw allow 10001/tcp comment 'NOVA: Stellarium telescope link' >/dev/null
  ufw allow 5353/udp comment 'mDNS: .local names' >/dev/null
  ufw allow 67/udp comment 'NOVA hotspot: addresses for phones (DHCP)' >/dev/null
  echo "Firewall (ufw): ports 5000 and 10001 (TCP), 5353 (UDP, for .local names) and 67 (UDP, the hotspot's addresses) are open"
elif command -v firewall-cmd >/dev/null && firewall-cmd --state >/dev/null 2>&1; then
  firewall-cmd --quiet --permanent --add-port=5000/tcp --add-port=10001/tcp --add-service=mdns --add-service=dhcp
  firewall-cmd --quiet --reload
  echo "Firewall (firewalld): ports 5000 and 10001 (TCP) and mDNS (for .local names) are open"
fi

echo "NOVA $(cat /opt/nova/VERSION 2>/dev/null || echo '(built here)') running: http://$(uname -n).local:5000"
echo "Choose drivers in NOVA (Equipment → Drivers…), or edit /etc/nova/indi.env and: nova restart"
echo "Later: nova update (newest release), nova doctor (checks everything), nova stop and nova start, nova help"
