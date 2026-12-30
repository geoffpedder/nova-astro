#!/usr/bin/env bash
# Puts NOVA's INDI server (indiserver.service) on or off, as /etc/nova/nova.env says:
#   Nova__IndiExternal=true   your own INDI server runs the drivers (at Nova__IndiHost:Nova__IndiPort): NOVA's is
#                             stopped, never started with the computer, and NOVA no longer starts it
#   anything else             NOVA's own INDI server, started with the computer and before NOVA
# Run as root, by install.sh and by "nova setup --own-indi" / "--nova-indi". Leaves NOVA itself as it is.
set -euo pipefail

external=no
grep -qsiE '^Nova__IndiExternal=(true|1|yes)[[:space:]]*$' /etc/nova/nova.env && external=yes
unit=/etc/systemd/system/nova.service
indi=/etc/systemd/system/indiserver.service

if [ "$external" = yes ]; then
  # NOVA's service asks for indiserver (After=/Wants=), which would start it with NOVA: take that out.
  [ -f "$unit" ] && sed -i -E '/^(After|Wants)=/ s/[[:space:]]*indiserver\.service//' "$unit"
  systemctl daemon-reload
  # Only NOVA's: indiserver.service is an everyday name, and may be how you run yours.
  if grep -qs NOVA "$indi"; then
    systemctl disable --now indiserver.service >/dev/null 2>&1 || true
  fi
else
  if [ -f "$unit" ]; then
    grep -qE '^After=.*indiserver\.service' "$unit" || sed -i -E '/^After=/ s/$/ indiserver.service/' "$unit"
    grep -qE '^Wants=.*indiserver\.service' "$unit" || sed -i -E '/^Wants=/ s/$/ indiserver.service/' "$unit"
  fi
  # NOVA's own service, when it wasn't installed because INDI was yours.
  if ! grep -qs NOVA "$indi" && [ -f /opt/nova/units/indiserver.service ]; then
    if [ -f "$indi" ]; then
      cp -L "$indi" "$indi.before-nova"
      echo "indiserver.service was there already: kept as $indi.before-nova"
      rm -f "$indi"
    fi
    install -m 644 /opt/nova/units/indiserver.service "$indi"
  fi
  systemctl daemon-reload
  if systemctl cat indiserver.service >/dev/null 2>&1; then
    systemctl enable indiserver.service >/dev/null
    systemctl start indiserver.service
  fi
fi
