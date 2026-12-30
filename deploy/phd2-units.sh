#!/usr/bin/env bash
# Puts NOVA's headless PHD2 services on or off, to match who runs PHD2:
#   NOVA (the default)       PHD2 on a virtual display, viewable in the browser on port 6080, when it's installed
#   you, your own way        Nova__Phd2External=true in /etc/nova/nova.env (nova setup --own-phd2): these stay off
# Run as root, by install.sh and by "nova setup --own-phd2" / "--nova-phd2".
set -euo pipefail

external=no
grep -qsiE '^Nova__Phd2External=(true|1|yes)[[:space:]]*$' /etc/nova/nova.env && external=yes
units=/etc/systemd/system
# phd2.service is an everyday name: whether the one there is NOVA's.
ours() { [ -f "$units/$1.service" ] && grep -q NOVA "$units/$1.service"; }

if [ "$external" = yes ]; then
  for unit in nova-screen phd2 nova-wm nova-display; do
    if ours "$unit"; then systemctl disable --now "$unit.service" >/dev/null 2>&1 || true; fi
  done
  exit 0
fi

# Headless PHD2 (optional): runs on a virtual display, viewable in the browser on port 6080.
if command -v phd2 >/dev/null && command -v Xvfb >/dev/null; then
  # NOVA's own copies, for when they weren't installed because PHD2 was yours. Yours is stopped first, and kept.
  for unit in nova-display nova-wm phd2 nova-screen; do
    if ! ours "$unit" && [ -f "/opt/nova/units/$unit.service" ]; then
      if [ -f "$units/$unit.service" ]; then
        systemctl disable --now "$unit.service" >/dev/null 2>&1 || true
        cp -L "$units/$unit.service" "$units/$unit.service.before-nova"
        echo "$unit.service was there already: stopped, and kept as $units/$unit.service.before-nova"
        rm -f "$units/$unit.service"
      fi
      install -m 644 "/opt/nova/units/$unit.service" "$units/$unit.service"
    fi
  done
  systemctl daemon-reload
  systemctl enable nova-display.service
  systemctl restart nova-display.service
  if command -v icewm >/dev/null || command -v openbox >/dev/null; then
    systemctl enable nova-wm.service
    systemctl restart nova-wm.service
    command -v icewm >/dev/null || echo "PHD2's screen uses Openbox: install icewm (nova setup does) for a taskbar of PHD2's windows."
  else
    echo "Without a window manager PHD2 won't fill its screen and its windows can't be moved. Fix: install icewm, then run this installer again."
  fi
  systemctl enable phd2.service
  systemctl restart phd2.service
  if command -v x11vnc >/dev/null && command -v websockify >/dev/null; then
    systemctl enable nova-screen.service
    systemctl restart nova-screen.service
    echo "PHD2 screen: http://$(uname -n).local:6080/vnc.html"
  else
    echo "For PHD2's screen in the browser: nova setup (or on Arch: sudo pacman -S x11vnc && yay -S novnc websockify)"
  fi
else
  echo "Headless PHD2 not set up. nova setup sets it up (on Arch, by hand:"
  echo "sudo pacman -S xorg-server-xvfb x11vnc icewm && yay -S phd2 novnc websockify, then run this installer again)."
fi
