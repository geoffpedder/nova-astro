#!/usr/bin/env bash
# Sets up a computer to run NOVA, starting from a fresh system: INDI and the ZWO drivers, ASTAP and a star database,
# headless PHD2 and the other pieces NOVA uses, then the latest NOVA release.
#   deploy/setup.sh             asks a few questions first (once NOVA is installed: nova setup)
#   --yes                       takes the suggested answers (d20 star database, headless PHD2, no GSC)
#   --database d05|d20|d50      the ASTAP star database, without asking; --no-phd2 leaves out guiding
#   --solver astap|asterion     the plate solver, without asking (Asterion: newer, much faster when blind)
#   --catalog tycho2|gaia-500   Asterion's star catalog, without asking
#   --brands zwo,qhy,...        on Arch, the equipment makers whose drivers to install (others get them all)
#   --build                     builds NOVA from a copy of the source instead of downloading a release
#   --release-file nova-….tar.gz  installs that downloaded release instead (no internet needed for NOVA itself)
#   --own-indi [HOST:PORT]      use your own INDI server (default localhost:7624): NOVA's own is switched off
#   --nova-indi                 back to NOVA's own INDI server
#   --own-phd2                  use your own PHD2, however you run it: NOVA's own is switched off (--nova-phd2: back)
#   --minimal                   only NOVA, a plate solver and, unless you have it, INDI: nothing else is installed
#                               or changed. Remembered; --full adds the rest after all
# Works on Arch (and Omarchy, EndeavourOS, Manjaro), Debian 13, Raspberry Pi OS (64-bit, trixie) and Ubuntu 26.04.
# On Debian, Raspberry Pi OS and Ubuntu, INDI built by hand (see docs/INSTALL.md) is noticed and left as it is.
# Run it as yourself (not with sudo): it asks for sudo when it needs it. Safe to run again: it only adds what's missing.
set -euo pipefail
REPO="${NOVA_REPO:-geoffpedder/nova-astro}"
HERE=""
[ -f "${BASH_SOURCE[0]:-}" ] && HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

assume_yes=no
build=no
release_file=""
database_choice=""
solver_choice=""
catalog_choice=""
phd2_choice=""
brands_choice=""
indi_choice=""
indi_address=""
phd2_runs=""
system_choice=""
while [ $# -gt 0 ]; do
  arg="$1"; shift
  case "$arg" in
    --yes|-y) assume_yes=yes ;;
    --build) build=yes ;;
    --release-file) release_file="${1:-}"; shift || true ;;
    --database) database_choice="${1:-}"; shift || true ;;
    --solver) solver_choice="${1:-}"; shift || true ;;
    --catalog) catalog_choice="${1:-}"; shift || true ;;
    --no-phd2) phd2_choice=no ;;
    --brands) brands_choice="${1:-}"; shift || true ;;
    --own-indi)
      indi_choice=own
      if [ $# -gt 0 ] && [ "${1#-}" = "$1" ]; then indi_address="$1"; shift; fi ;;
    --nova-indi) indi_choice=nova ;;
    --own-phd2) phd2_runs=own ;;
    --nova-phd2) phd2_runs=nova ;;
    --minimal) system_choice=minimal ;;
    --full) system_choice=full ;;
    -h|--help) sed -n '2,19p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Unknown option: $arg (try --help)" >&2; exit 1 ;;
  esac
done
if [ -n "$release_file" ]; then
  [ -f "$release_file" ] || { echo "--release-file: no such file: $release_file" >&2; exit 1; }
  release_file="$(cd "$(dirname "$release_file")" && pwd)/$(basename "$release_file")"
fi
case "$database_choice" in ""|d05|d20|d50) ;; *) echo "--database takes d05, d20 or d50" >&2; exit 1 ;; esac
case "$solver_choice" in ""|astap|asterion) ;; *) echo "--solver takes astap or asterion" >&2; exit 1 ;; esac
case "$catalog_choice" in ""|tycho2|gaia-500) ;; *) echo "--catalog takes tycho2 or gaia-500" >&2; exit 1 ;; esac
[ -n "$catalog_choice" ] && [ -z "$solver_choice" ] && solver_choice=asterion
[ -n "$database_choice" ] && [ "$solver_choice" = asterion ] && { echo "--database is for ASTAP, not Asterion (that's --catalog)" >&2; exit 1; }
# Your own INDI server: HOST:PORT (or just HOST), localhost:7624 by default.
indi_host=localhost
indi_port=7624
if [ -n "$indi_address" ]; then
  indi_host="${indi_address%%:*}"
  [ "$indi_address" != "$indi_host" ] && indi_port="${indi_address##*:}"
  [[ "$indi_port" =~ ^[0-9]+$ ]] && [ -n "$indi_host" ] || { echo "--own-indi takes HOST:PORT, e.g. localhost:7624" >&2; exit 1; }
fi
# What nova.env says already: your own INDI and PHD2, and --minimal, stay as chosen until told otherwise.
is_set() { grep -qsiE "^$1=(true|1|yes)[[:space:]]*$" /etc/nova/nova.env; }
installed=no
[ -x /opt/nova/Nova.Server ] && installed=yes
own_indi=no
{ [ "$indi_choice" = own ] || { [ -z "$indi_choice" ] && is_set Nova__IndiExternal; }; } && own_indi=yes
minimal=no
{ [ "$system_choice" = minimal ] || { [ -z "$system_choice" ] && is_set Nova__Minimal; }; } && minimal=yes
# Only who runs INDI or PHD2 asked about (--own-indi, --nova-phd2, ...) where NOVA is installed: just that.
services_only=no
if [ "$installed" = yes ] && [ -n "$indi_choice$phd2_runs" ] && [ "$build" = no ] \
  && [ -z "$solver_choice$catalog_choice$database_choice$brands_choice$release_file$phd2_choice$system_choice" ]; then
  services_only=yes
fi
# Only the plate solver asked about (--solver, --catalog or --database) where NOVA is installed: just that, leaving
# the packages, drivers, PHD2 and NOVA itself alone.
solver_only=no
if [ -x /opt/nova/Nova.Server ] && [ -n "$solver_choice$catalog_choice$database_choice" ] && [ "$build" = no ] \
  && [ -z "$release_file" ] && [ -z "$brands_choice$system_choice" ]; then
  solver_only=yes
fi

if [ "$(id -u)" -eq 0 ]; then
  echo "Run this as yourself, not with sudo: NOVA runs as the user who sets it up, and it asks for sudo when needed." >&2
  exit 1
fi

say() { printf '\n\e[1m%s\e[0m\n' "$*"; }
has() { command -v "$1" >/dev/null 2>&1; }
# ask "Question?" y|n: the answer, or the suggested one with --yes or when nobody's there to answer.
ask() {
  local reply
  if [ "$assume_yes" = yes ] || [ ! -r /dev/tty ]; then [ "$2" = y ]; return; fi
  if [ "$2" = y ]; then read -r -p "$1 [Y/n] " reply </dev/tty || reply=""; else read -r -p "$1 [y/N] " reply </dev/tty || reply=""; fi
  [[ "${reply:-$2}" =~ ^[Yy] ]]
}

# One of NOVA's settings, in nova.env: install.sh only creates that file, so it's changed by key, leaving the rest.
set_setting() {
  if sudo grep -q "^$1=" /etc/nova/nova.env; then sudo sed -i "s|^$1=.*|$1=$2|" /etc/nova/nova.env
  else echo "$1=$2" | sudo tee -a /etc/nova/nova.env >/dev/null; fi
}
drop_setting() { sudo sed -i "/^$1=/d" /etc/nova/nova.env; }
# A script of NOVA's: the copy beside this one, or the installed one.
script() { if [ -n "$HERE" ] && [ -f "$HERE/$1" ]; then echo "$HERE/$1"; else echo "/opt/nova/scripts/$1"; fi; }

# NOVA's own INDI server, or yours (--own-indi / --nova-indi): nova.env says which, and indi-units.sh puts NOVA's
# indiserver.service on or off to match. NOVA restarts to connect to the one chosen.
switch_indi() {
  [ -n "$indi_choice" ] && [ -f /etc/nova/nova.env ] || return 0
  if [ "$indi_choice" = own ]; then
    say "INDI: your own server, at $indi_host:$indi_port"
    own_indi_settings
    sudo bash "$(script indi-units.sh)"
    echo "NOVA's own INDI server is off and won't start with the computer. Your server chooses the drivers."
    (exec 3<>"/dev/tcp/$indi_host/$indi_port") 2>/dev/null \
      || echo "Nothing answers at $indi_host:$indi_port yet: NOVA connects once your INDI server is running."
  else
    say "INDI: NOVA's own server"
    drop_setting Nova__IndiExternal
    set_setting Nova__IndiHost localhost
    set_setting Nova__IndiPort 7624
    if ! has indiserver; then
      echo "There's no indiserver on this computer: run nova setup to install INDI, then nova restart." >&2
    fi
    echo "Stop your own INDI server first if it uses port 7624, or the two will compete for it."
    sudo bash "$(script indi-units.sh)"
  fi
  sudo systemctl try-restart nova
}
own_indi_settings() {
  set_setting Nova__IndiExternal true
  set_setting Nova__IndiHost "$indi_host"
  set_setting Nova__IndiPort "$indi_port"
}

# The same for PHD2 (--own-phd2 / --nova-phd2), with phd2-units.sh.
switch_phd2() {
  [ -n "$phd2_runs" ] && [ -f /etc/nova/nova.env ] || return 0
  if [ "$phd2_runs" = own ]; then
    say "PHD2: your own"
    set_setting Nova__Phd2External true
    sudo bash "$(script phd2-units.sh)"
    echo "NOVA connects to it once it's running with Tools > Enable Server on. NOVA doesn't start it or show its screen."
  else
    say "PHD2: NOVA's own"
    drop_setting Nova__Phd2External
    has phd2 && echo "Close your own PHD2 first if it's running, or the two will compete for the guide camera."
    sudo bash "$(script phd2-units.sh)"
  fi
  sudo systemctl try-restart nova
}

# These choices have to be known before NOVA's installer first starts anything: otherwise it would start its own
# INDI server beside yours, and put its services in the place of yours.
settings_before_install() {
  [ -n "$indi_choice$phd2_runs$system_choice" ] || return 0
  if [ ! -f /etc/nova/nova.env ]; then
    local template="$HERE/nova.env"
    if [ -z "$HERE" ] || [ ! -f "$template" ]; then
      template="$work/nova.env"
      curl -fsSL -o "$template" "https://raw.githubusercontent.com/$REPO/main/deploy/nova.env"
    fi
    sudo install -D -m 644 "$template" /etc/nova/nova.env
  fi
  [ "$indi_choice" = own ] && own_indi_settings
  [ "$phd2_runs" = own ] && set_setting Nova__Phd2External true
  case "$system_choice" in
    minimal) set_setting Nova__Minimal true ;;
    full) drop_setting Nova__Minimal ;;
  esac
  return 0
}

if [ "$services_only" = yes ]; then
  case "$indi_choice" in
    own)
      echo "NOVA will use your INDI server at $indi_host:$indi_port, and switch its own off (it won't start with the computer)."
      echo "Equipment → Drivers… then has nothing to choose: your server runs the drivers." ;;
    nova) echo "NOVA will start its own INDI server again (port 7624), with the drivers chosen in Equipment → Drivers…" ;;
  esac
  case "$phd2_runs" in
    own) echo "NOVA will use the PHD2 you run yourself (port 4400), and switch its own off." ;;
    nova) echo "NOVA will run PHD2 itself again, without a screen, when it's installed." ;;
  esac
  echo "Nothing else changes."
  ask "Go ahead?" y || { echo "Nothing changed."; exit 0; }
  switch_indi
  switch_phd2
  [ -f "$HERE/doctor.sh" ] && { say "Checking everything"; bash "$HERE/doctor.sh" || true; }
  exit 0
fi

# --- Which system is this? ---
. /etc/os-release
family=""
case " ${ID:-} ${ID_LIKE:-} " in
  *" arch "*) family=arch ;;
  *" ubuntu "*) family=ubuntu ;;
  *" debian "*|*" raspbian "*) family=debian ;;
esac
codename="${UBUNTU_CODENAME:-${VERSION_CODENAME:-}}"

if [ "$family" = arch ]; then
  arch="$(uname -m)"
else
  arch="$(dpkg --print-architecture 2>/dev/null || uname -m)"
fi
case "$arch" in
  x86_64|amd64) rid=linux-x64 ;;
  aarch64|arm64) rid=linux-arm64 ;;
  armhf|armv7l)
    echo "This is a 32-bit system. NOVA needs a 64-bit one: on a Raspberry Pi 4 or 5, install the 64-bit Raspberry Pi OS." >&2
    exit 1 ;;
  *) echo "There's no NOVA build for $arch. It needs a 64-bit PC or a Raspberry Pi 4 or 5." >&2; exit 1 ;;
esac

case "$family" in
  arch)
    # Systems built on Arch that only use their own packages (StellarMate OS) have no [core] in pacman.conf, so
    # pacman can't find what NOVA needs: say so now rather than after twenty "target not found" errors.
    if ! grep -q '^[[:space:]]*\[core\]' /etc/pacman.conf 2>/dev/null; then
      echo "This system doesn't use Arch Linux's own packages (pacman.conf has no [core] list), so pacman can't" >&2
      echo "install what NOVA needs. That's how StellarMate OS is set up. Use Raspberry Pi OS (64-bit), Debian," >&2
      echo "Ubuntu or plain Arch instead." >&2
      exit 1
    fi ;;
  debian)
    # INDI 2 (which has the ZWO AM3/AM5 driver) comes from Astroberry's repository, built for Debian 13 only.
    if [ "$codename" != trixie ]; then
      echo "NOVA's setup needs Debian 13 (trixie) or Raspberry Pi OS based on it; this is ${PRETTY_NAME:-$codename}." >&2
      echo "Older releases ship INDI 1.9, which has no driver for ZWO's AM3/AM5 mounts." >&2
      exit 1
    fi ;;
  ubuntu)
    # INDI's own Ubuntu packages (ppa:mutlaqja/ppa) are only kept up to date for recent releases.
    index="https://ppa.launchpadcontent.net/mutlaqja/ppa/ubuntu/dists/$codename/main/binary-amd64/Packages.xz" ;;
  *)
    echo "This setup knows Arch, Debian, Raspberry Pi OS and Ubuntu; this is ${PRETTY_NAME:-unknown}." >&2
    echo "On other systems install INDI 2, ASTAP and (optionally) PHD2 yourself, then: deploy/update.sh" >&2
    exit 1 ;;
esac

# INDI built by hand (docs/INSTALL.md: Building INDI yourself): an indiserver that no package owns. It's left as it
# is: INDI's packages would overwrite it, and so would PHD2's, which need them.
indi_built=no
if [ "$family" != arch ] && has indiserver && ! dpkg -S "$(readlink -f "$(command -v indiserver)")" >/dev/null 2>&1; then
  indi_built=yes
fi
# With --minimal, INDI is only installed when there's none to use: not with your own server (which may be on another
# computer), nor when it's here already.
leave_indi=$indi_built
[ "$minimal" = yes ] && { [ "$own_indi" = yes ] || has indiserver; } && leave_indi=yes

# A minimal Debian or Ubuntu may lack the download tools the checks below use.
if [ "$family" != arch ] && { ! has curl || { [ "$leave_indi" = no ] && ! has xz; }; }; then
  sudo apt-get update && sudo apt-get install -y $([ "$minimal" = yes ] && echo --no-install-recommends) curl $([ "$leave_indi" = yes ] || echo xz-utils)
fi
# (grep -c reads the whole list: grep -q would stop early, and pipefail would take xz's broken pipe as a failure.)
if [ "$family" = ubuntu ] && [ "$leave_indi" = no ] && [ "$(curl -fsSL "$index" 2>/dev/null | xz -dc 2>/dev/null | grep -c '^Package: indi-bin$')" = 0 ]; then
  echo "INDI's Ubuntu packages aren't built for ${PRETTY_NAME:-$codename}. Use Ubuntu 26.04 or newer." >&2
  exit 1
fi

# --- Questions, all up front, so the rest runs by itself ---
say "Setting up NOVA on ${PRETTY_NAME:-this computer} ($rid)"
if [ "$assume_yes" = no ] && [ -r /dev/tty ] && [ "$solver_only" = no ]; then
  echo "Questions first; then it installs without stopping (apart from sudo's password)."
fi

# Debian and Ubuntu get every INDI driver in one package; on Arch each maker's drivers are their own AUR package
# (built from source), so only the ones you need. Mounts like ZWO AM, iOptron, Pegasus and LX200 types are in INDI itself.
# key|AUR packages|what for
brand_table="zwo|libindi-asi-git|ZWO: ASI cameras, EFW filter wheels, EAF focusers, CAA rotators
qhy|libindi-qhy|QHY cameras and filter wheels
playerone|libindi-playerone|Player One cameras
touptek|libindi-toupcam|ToupTek cameras
svbony|libindi-svbony libindi-svbonycam|SVBONY cameras
dslr|libindi-gphoto|Canon, Nikon and other DSLR or mirrorless cameras
atik|libindi-atik|Atik cameras
moravian|libindi-mi|Moravian cameras
sx|libindi-sx|Starlight Xpress cameras and filter wheels
eqmod|libindi-eqmod|Sky-Watcher and Orion EQ mounts (EQMod)
celestron|libindi-celestronaux|Celestron mounts on the AUX port"
brands=""
if [ "$family" = arch ] && [ "$solver_only" = no ] && { [ "$leave_indi" = no ] || [ -n "$brands_choice" ]; }; then
  if [ -n "$brands_choice" ]; then
    for key in ${brands_choice//,/ }; do
      grep -q "^$key|" <<<"$brand_table" || { echo "--brands: unknown maker \"$key\" (choose from: $(cut -d'|' -f1 <<<"$brand_table" | paste -sd' '))" >&2; exit 1; }
      brands="$brands $key"
    done
  else
    brands=" zwo"
    if [ "$assume_yes" = no ] && [ -r /dev/tty ]; then
      echo
      echo "Whose equipment do you have? (Drivers for ZWO AM, iOptron, Pegasus and LX200-type mounts come with INDI.)"
      n=0
      while IFS='|' read -r key packages what; do n=$((n + 1)); printf '  %2d) %s\n' "$n" "$what"; done <<<"$brand_table"
      read -r -p "Numbers separated by spaces [1] " picked </dev/tty || picked=""
      if [ -n "$picked" ]; then
        brands=""
        for number in ${picked//,/ }; do
          key="$(sed -n "${number}p" <<<"$brand_table" 2>/dev/null | cut -d'|' -f1)"
          [ -n "$key" ] && brands="$brands $key" || echo "  (ignoring \"$number\")"
        done
      fi
    fi
  fi
fi

astap_found=""
for candidate in /opt/astap/astap /opt/astap/astap_cli /usr/bin/astap /usr/local/bin/astap /usr/bin/astap_cli; do
  [ -x "$candidate" ] && { astap_found=$candidate; break; }
done
# The plate solver: ASTAP, or Asterion (https://github.com/asterion-solver/asterion), which answers ASTAP's
# command line when started as astap. Asterion lives in /opt/asterion with its catalogs; nova.env points NOVA at it.
asterion_dir=/opt/asterion
solver=$solver_choice
if [ -z "$solver" ]; then
  if grep -qs "^Nova__AstapPath=$asterion_dir/" /etc/nova/nova.env; then solver=asterion
  elif [ -n "$astap_found" ] || [ -n "$database_choice" ]; then solver=astap
  else
    solver=astap
    if [ "$assume_yes" = no ] && [ -r /dev/tty ]; then
      echo
      echo "Which plate solver?"
      echo "  1) ASTAP      the long-standing choice (suggested)"
      echo "  2) Asterion   newer and much faster, above all when the mount doesn't know where it's pointing"
      read -r -p "Which one? [1] " choice </dev/tty || choice=1
      case "${choice:-1}" in 2|asterion|Asterion) solver=asterion ;; esac
    fi
  fi
fi

database=""
catalog=""
if [ "$solver" = asterion ]; then
  if [ -n "$catalog_choice" ]; then
    if [ -f "$asterion_dir/catalogs/$catalog_choice.astx" ]; then echo "Asterion's $catalog_choice catalog is already installed."
    else catalog=$catalog_choice; fi
  elif compgen -G "$asterion_dir/catalogs/*.astx" >/dev/null; then
    echo "Asterion's star catalog is already installed (nova setup --catalog gaia-500 adds another)."
  else
    echo
    echo "Asterion needs a star catalog (a large download):"
    echo "  1) tycho2     300 MB   fields of view 0.7° and wider: most telescopes (suggested)"
    echo "  2) gaia-500   1.5 GB   long focal lengths, fields down to 0.15°"
    choice=1
    if [ "$assume_yes" = no ] && [ -r /dev/tty ]; then read -r -p "Which one? [1] " choice </dev/tty || choice=1; fi
    case "${choice:-1}" in 2|gaia-500) catalog=gaia-500 ;; *) catalog=tycho2 ;; esac
  fi
elif [ -n "$database_choice" ]; then
  # Asked for by name: installed alongside any other (e.g. d50 after d20), unless it's already there.
  if compgen -G "/opt/astap/${database_choice}_*" >/dev/null; then echo "ASTAP's $database_choice star database is already installed."
  else database=$database_choice; fi
elif compgen -G '/opt/astap/*.1476' >/dev/null || compgen -G '/opt/astap/*.290' >/dev/null; then
  echo "ASTAP's star database is already installed (nova setup --database d50 adds another)."
else
  echo
  echo "Plate solving needs one of ASTAP's star databases (it's a large download):"
  echo "  1) d05   100 MB   wide fields (short lenses)"
  echo "  2) d20   400 MB   suits most telescopes (suggested)"
  echo "  3) d50   900 MB   long focal lengths and small fields"
  choice=2
  if [ "$assume_yes" = no ] && [ -r /dev/tty ]; then read -r -p "Which one? [2] " choice </dev/tty || choice=2; fi
  case "${choice:-2}" in 1|d05) database=d05 ;; 3|d50) database=d50 ;; *) database=d20 ;; esac
fi

[ "$solver_only" = no ] && echo
phd2=no
phd2_failed=no
if [ "$solver_only" = no ] && [ "$installed" = no ] && [ "$minimal" = yes ] && [ -z "$phd2_runs" ] && has phd2; then
  phd2_runs=own # already on a computer set up its own way: it's yours
fi
if [ "$solver_only" = yes ]; then
  :
elif [ "$phd2_runs" = own ] || { [ -z "$phd2_runs" ] && is_set Nova__Phd2External; }; then
  echo "PHD2: NOVA uses your own."
elif [ "$minimal" = yes ]; then
  : # in the list of what's left out
elif [ "$indi_built" = yes ]; then
  echo "INDI here was built by hand ($(command -v indiserver)), so setup leaves it as it is, and leaves out PHD2: its"
  echo "packages need INDI's, which would overwrite yours. NOVA's own guider needs nothing more."
elif has phd2; then
  echo "PHD2 is already installed."
elif [ "$phd2_choice" != no ]; then
  ask "Set up PHD2 for guiding? It runs without a screen, and you see it in NOVA's Guiding tab." y && phd2=yes
fi

gsc=no
if [ "$family" != arch ] && [ "$solver_only" = no ] && [ "$minimal" = no ] && ! { has gsc && [ -d /usr/share/GSC ]; }; then
  ask "Install the GSC star catalog? Only INDI's CCD Simulator uses it, to draw stars (a 200 MB download)." n && gsc=yes
fi

# While the repository is private, releases can only be downloaded by a signed-in GitHub CLI.
public=yes
[ "$solver_only" = no ] && [ "$build" = no ] && [ -z "$release_file" ] && ! curl -fsS -o /dev/null "https://api.github.com/repos/$REPO" 2>/dev/null && public=no

# NOVA built here from its source (install.sh leaves no VERSION file then) is newer than the latest release, or at
# least different: left as it is unless --build rebuilds it or --release-file replaces it. nova update still
# switches to the latest release when that's what's wanted.
keep_build=no
if [ "$build" = no ] && [ -z "$release_file" ] && [ -x /opt/nova/Nova.Server ] && [ ! -f /opt/nova/VERSION ]; then
  keep_build=yes
  public=yes # nothing to download from GitHub, so no GitHub CLI needed either
fi

if [ "$build" = yes ] && [ ! -f "$HERE/publish.sh" ]; then
  echo "--build needs a copy of NOVA's source: git clone https://github.com/$REPO, then run its deploy/setup.sh." >&2
  exit 1
fi

extras="Avahi (so <name>.local works), polkit, udisks2 (saving to USB drives), iw, ffmpeg and v4l-utils (the webcam view), hostapd (the Wi-Fi hotspot), ttyd (the terminal), BlueZ and Bleak (ZWO mounts over Bluetooth)"

# What installing the plate solver chosen adds (nothing when it's all there already).
solver_summary() {
  if [ "$solver" = asterion ]; then
    [ -x "$asterion_dir/asterion" ] || echo "  Asterion (plate solving), from its GitHub release"
    [ -n "$catalog" ] && echo "  Asterion's $catalog star catalog"
  else
    [ -z "$astap_found" ] && echo "  ASTAP (plate solving)"
    [ -n "$database" ] && echo "  ASTAP's $database star database"
  fi
  return 0
}

if [ "$solver_only" = yes ]; then
  todo="$(solver_summary)"
  if [ -n "$todo" ]; then
    echo
    echo "About to install, for plate solving with $([ "$solver" = asterion ] && echo Asterion || echo ASTAP):"
    echo "$todo"
    echo "Nothing else changes: the packages, drivers, PHD2 and NOVA stay as they are."
    ask "Go ahead?" y || { echo "Nothing installed."; exit 0; }
  fi
else
  echo
  echo "About to install:"
  if [ "$minimal" = yes ] && [ "$leave_indi" = yes ]; then
    for key in $brands; do echo "  INDI's drivers for $(grep "^$key|" <<<"$brand_table" | cut -d'|' -f3)"; done
  elif [ "$minimal" = yes ] && [ "$family" != arch ]; then
    echo "  INDI with all its drivers"
  elif [ "$family" = arch ]; then
    echo "  INDI, with drivers for:"
    for key in $brands; do echo "    $(grep "^$key|" <<<"$brand_table" | cut -d'|' -f3)"; done
    [ "$minimal" = yes ] || echo "  $extras"
  elif [ "$indi_built" = yes ]; then
    echo "  INDI: your own build, left as it is"
    echo "  $extras"
  else
    echo "  INDI with all its drivers, $extras"
  fi
  solver_summary
  [ "$phd2" = yes ] && echo "  PHD2 with a virtual screen (Xvfb, IceWM, x11vnc, noVNC)"
  [ "$gsc" = yes ] && echo "  the GSC star catalog"
  [ "$public" = no ] && echo "  the GitHub CLI, to download NOVA from its private repository"
  if [ "$build" = yes ]; then echo "  build tools, then NOVA built from $(dirname "$HERE")"
  elif [ -n "$release_file" ]; then echo "  NOVA from $(basename "$release_file")"
  elif [ "$keep_build" = yes ]; then echo "  NOVA: your own build, left as it is"
  else echo "  the latest NOVA release"; fi
  if [ "$minimal" = yes ]; then
    echo "Left as it is, or left out (--full adds it):"
    [ "$leave_indi" = yes ] && echo "  INDI: $([ "$own_indi" = yes ] && echo "your own server" || echo "the one that's here")"
    echo "  $extras"
    [ "$phd2_runs" = own ] || is_set Nova__Phd2External || has phd2 || echo "  PHD2 (NOVA's own guider needs nothing more)"
    echo "  the firewall, Bluetooth, network name and time server settings"
  fi
  [ "$family" = arch ] && [ "$leave_indi$minimal" != yesyes ] && echo "Arch first updates the whole system (pacman -Syu), as it should before installing anything."
  ask "Go ahead?" y || { echo "Nothing installed."; exit 0; }
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Downloads a SourceForge file of ASTAP's to $work.
astap_download() { curl -fL# --retry 3 -o "$work/$2" "https://sourceforge.net/projects/astap-program/files/$1/download"; }

# unzip, for the solvers' downloads: the package steps install it, but nova setup --solver skips those.
need_unzip() {
  has unzip && return 0
  if [ "$family" = arch ]; then sudo pacman -S --needed --noconfirm unzip; else sudo apt-get install -y unzip; fi
}

# The command-line ASTAP: all NOVA uses, and it needs no desktop libraries.
install_astap_cli() {
  local zip=amd64
  [ "$rid" = linux-arm64 ] && zip=aarch64
  say "ASTAP"
  astap_download "linux_installer/astap_command-line_version_Linux_$zip.zip" astap_cli.zip
  need_unzip
  (cd "$work" && unzip -o -q astap_cli.zip astap_cli)
  sudo install -d /opt/astap
  sudo install -m 755 "$work/astap_cli" /opt/astap/astap_cli
}

# Asterion from its latest GitHub release (checked against the release's checksums), linked as astap so NOVA can
# call it the way it calls ASTAP, then the catalog chosen. The catalogs folder is the user's, so the download
# itself runs without sudo.
install_asterion() {
  local arch=x86_64 tag version zip base
  [ "$rid" = linux-arm64 ] && arch=aarch_64
  if [ ! -x "$asterion_dir/asterion" ]; then
    say "Asterion"
    tag="$(curl -fsSL https://api.github.com/repos/asterion-solver/asterion/releases/latest | sed -n 's/.*"tag_name": *"\([^"]*\)".*/\1/p' | head -1)"
    [ -n "$tag" ] || { echo "Couldn't find Asterion's latest release on GitHub." >&2; exit 1; }
    version="${tag#v}"
    zip="asterion-$version-linux-$arch.zip"
    base="https://github.com/asterion-solver/asterion/releases/download/$tag"
    curl -fL# --retry 3 -o "$work/$zip" "$base/$zip"
    curl -fsSL --retry 3 -o "$work/asterion-sums.txt" "$base/checksums_sha256.txt"
    (cd "$work" && grep " \*\?$zip\$" asterion-sums.txt | sha256sum -c --quiet -) \
      || { echo "Asterion's download doesn't match its checksum: not installing it." >&2; exit 1; }
    need_unzip
    (cd "$work" && unzip -o -q "$zip")
    sudo install -d "$asterion_dir"
    sudo install -m 755 "$work/asterion-$version-linux-$arch/asterion" "$asterion_dir/asterion"
    sudo ln -sfn asterion "$asterion_dir/astap"
  fi
  sudo install -d -o "$(id -un)" "$asterion_dir/catalogs"
  if [ -n "$catalog" ]; then
    say "Asterion's $catalog star catalog"
    ASTERION_CATALOGS="$asterion_dir/catalogs" "$asterion_dir/asterion" --plain --download-catalog "$catalog"
  fi
}

# The plate solver chosen (ASTAP's star database is installed separately).
install_solver() {
  if [ "$solver" = asterion ]; then install_asterion
  elif [ -z "$astap_found" ]; then install_astap_cli; fi
}

# ASTAP's star database chosen: a .deb from its SourceForge page, or on Arch the AUR package (setup_arch adds it to
# its other AUR packages instead).
install_astap_database() {
  say "ASTAP's $database star database"
  if [ "$family" = arch ]; then
    local aur=""
    for helper in yay paru; do has "$helper" && { aur=$helper; break; }; done
    [ -n "$aur" ] || { echo "ASTAP's star databases come from the AUR: install yay, or run nova setup on its own, which does." >&2; exit 1; }
    "$aur" -S --needed "$database-star-db-astap"
  else
    astap_download "star_databases/${database}_star_database.deb" "$database.deb"
    sudo apt-get install -y "$work/$database.deb"
  fi
}

# Points NOVA at the solver chosen.
point_nova_at_solver() {
  [ -f /etc/nova/nova.env ] || return 0
  if [ "$solver" = asterion ]; then
    if ! grep -qs "^Nova__AstapPath=$asterion_dir/astap\$" /etc/nova/nova.env; then
      say "Plate solving with Asterion"
      set_setting Nova__AstapPath "$asterion_dir/astap"
      set_setting ASTERION_CATALOGS "$asterion_dir/catalogs"
      sudo systemctl try-restart nova
    fi
  elif grep -qs "^Nova__AstapPath=$asterion_dir/" /etc/nova/nova.env; then
    say "Plate solving with ASTAP"
    sudo sed -i -e "\|^Nova__AstapPath=$asterion_dir/|d" -e '/^ASTERION_CATALOGS=/d' /etc/nova/nova.env
    sudo systemctl try-restart nova
  fi
}

# --- Arch ---
setup_arch() {
  local aur=""
  for helper in yay paru; do has "$helper" && { aur=$helper; break; }; done
  # With --minimal there may be nothing to fetch from the AUR.
  if [ -z "$aur" ] && { [ "$minimal" = no ] || [ -n "$brands$database" ] || [ "$build" = yes ]; }; then
    say "AUR helper"
    echo "The ZWO drivers, ASTAP's star database and PHD2 come from the AUR, so this installs yay to fetch them."
    sudo pacman -S --needed --noconfirm base-devel git
    git clone --depth 1 https://aur.archlinux.org/yay-bin.git "$work/yay-bin"
    (cd "$work/yay-bin" && makepkg -si --noconfirm)
    aur=yay
  fi

  local packages="libindi avahi nss-mdns polkit udisks2 iw ffmpeg v4l-utils hostapd ttyd bluez bluez-utils python-bleak curl unzip"
  [ "$minimal" = yes ] && packages="$([ "$leave_indi" = yes ] || echo libindi) curl unzip icu"
  [ "$phd2" = yes ] && packages="$packages xorg-server-xvfb x11vnc icewm python-build"
  [ "$public" = no ] && packages="$packages github-cli"
  [ "$build" = yes ] && packages="$packages git dotnet-sdk nodejs npm"
  say "Packages"
  # Installing on Arch without updating everything can break it, except that nothing new may be needed.
  # shellcheck disable=SC2086
  if [ "$minimal" = no ] || [ "$leave_indi" = no ] || ! pacman -Qq $packages >/dev/null 2>&1; then
    # shellcheck disable=SC2086
    sudo pacman -Syu --needed --noconfirm $packages
  else echo "Nothing to add."; fi

  # The command-line ASTAP from its SourceForge page, as on Debian: the AUR's astap builds the desktop program
  # from a source download that isn't always there (it was gone in October 2026), and NOVA needs only the CLI.
  install_solver

  local aur_packages=""
  local key
  for key in $brands; do
    # Already there, perhaps as libindi-asi (libindi-asi-git: the plain package can be pinned to an older libindi).
    [ "$key" = zwo ] && has indi_asi_ccd && continue
    aur_packages="$aur_packages $(grep "^$key|" <<<"$brand_table" | cut -d'|' -f2)"
  done
  [ -n "$database" ] && aur_packages="$aur_packages $database-star-db-astap"
  local confirm=""
  [ "$assume_yes" = yes ] && confirm="--noconfirm"
  if [ -n "$aur_packages" ]; then
    say "AUR packages:$aur_packages"
    # shellcheck disable=SC2086
    "$aur" -S --needed $confirm $aur_packages
  fi

  # On its own, last: PHD2 is optional and built from its source, which can stop compiling for a while after an Arch
  # update (wxWidgets 3.4 in December 2026). NOVA is installed either way.
  if [ "$phd2" = yes ]; then
    say "PHD2, from the AUR"
    # shellcheck disable=SC2086
    if ! "$aur" -S --needed $confirm phd2; then
      phd2=no
      phd2_failed=yes
      echo "PHD2 couldn't be installed (see above): carrying on without it." >&2
    elif ! "$aur" -S --needed $confirm novnc websockify; then
      echo "noVNC couldn't be installed (see above): PHD2 works, but its screen won't show in the browser." >&2
      echo "To try again later: $aur -S novnc websockify, then nova setup" >&2
    fi
  fi
}

# --- Debian, Raspberry Pi OS and Ubuntu ---
# ttyd (the terminal in NOVA's Activity tab): from the system's packages where it has one (Ubuntu), otherwise ttyd's
# own ready-made program from its GitHub release, checked against the release's checksums (Debian 13 and Raspberry
# Pi OS have no package). Optional: NOVA works without it.
TTYD_VERSION=1.7.7
install_ttyd() {
  has ttyd && return 0
  if apt-cache show ttyd >/dev/null 2>&1; then sudo apt-get install -y ttyd && return 0; fi
  local build
  case "$(uname -m)" in
    x86_64) build=x86_64 ;;
    aarch64) build=aarch64 ;;
    *) echo "No ttyd for $(uname -m): the terminal in NOVA's Activity tab won't be offered."; return 0 ;;
  esac
  say "ttyd $TTYD_VERSION (the terminal), from its GitHub release"
  local base="https://github.com/tsl0922/ttyd/releases/download/$TTYD_VERSION"
  if curl -fsSL -o "$work/ttyd.$build" "$base/ttyd.$build" && curl -fsSL -o "$work/ttyd.sums" "$base/SHA256SUMS"      && (cd "$work" && grep " ttyd.$build\$" ttyd.sums | sha256sum -c --status); then
    sudo install -m 755 "$work/ttyd.$build" /usr/local/bin/ttyd
  else
    echo "Couldn't download ttyd (checksum or network): the terminal in NOVA's Activity tab won't be offered." >&2
  fi
  return 0
}

setup_apt() {
  # --minimal adds what's missing without upgrading what's there.
  local add="sudo apt-get install -y"
  [ "$minimal" = yes ] && add="$add --no-upgrade --no-install-recommends"
  say "Package lists"
  sudo apt-get update
  $add ca-certificates curl unzip $([ "$leave_indi$minimal" = yesyes ] || echo gpg xz-utils)

  if [ "$minimal" = yes ] && [ "$leave_indi" = yes ]; then
    : # no other repositories needed
  elif [ "$indi_built" = yes ]; then
    # Ubuntu's universe has some of the packages below; INDI's own repository isn't needed.
    [ "$family" = ubuntu ] && { sudo apt-get install -y software-properties-common && sudo add-apt-repository -y universe; }
  elif [ "$family" = debian ]; then
    if [ ! -f /etc/apt/sources.list.d/astroberry.sources ]; then
      say "Astroberry's repository (current INDI for Debian and Raspberry Pi OS)"
      sudo install -d -m 755 /etc/apt/keyrings
      curl -fsSL https://astroberry.io/debian/astroberry.asc | sudo gpg --dearmor --yes -o /etc/apt/keyrings/astroberry.gpg
      curl -fsSL https://astroberry.io/debian/astroberry.sources | sudo tee /etc/apt/sources.list.d/astroberry.sources >/dev/null
    fi
  else
    sudo apt-get install -y software-properties-common
    say "INDI's own repository for Ubuntu"
    sudo add-apt-repository -y universe
    sudo add-apt-repository -y ppa:mutlaqja/ppa
    if [ "$phd2" = yes ]; then
      say "PHD2's repository for Ubuntu"
      sudo add-apt-repository -y ppa:pch/phd2
    fi
  fi
  sudo apt-get update

  # The self-contained NOVA build still needs the system's ICU (text and number formats).
  local icu
  icu="$(apt-cache pkgnames libicu | grep -E '^libicu[0-9]+$' | sort -V | tail -1)"
  local indi="indi-bin libindi1 indi-3rdparty-drivers"
  [ "$leave_indi" = yes ] && indi=""
  local packages="$indi avahi-daemon libnss-mdns polkitd udisks2 iw ffmpeg v4l-utils hostapd bluez python3-bleak tar $icu"
  [ "$minimal" = yes ] && packages="$indi tar $icu"
  [ "$phd2" = yes ] && packages="$packages phd2 xvfb x11vnc icewm novnc websockify"
  [ "$gsc" = yes ] && packages="$packages gsc"
  [ "$public" = no ] && packages="$packages gh"
  [ "$build" = yes ] && packages="$packages git nodejs npm"
  say "Packages"
  # shellcheck disable=SC2086
  $add $packages
  [ "$minimal" = yes ] || install_ttyd

  install_solver
  [ -n "$database" ] && install_astap_database
  return 0
}

if [ "$solver_only" = yes ]; then
  install_solver
  [ -n "$database" ] && install_astap_database
  point_nova_at_solver
  switch_indi
  switch_phd2
  if [ -f "$HERE/doctor.sh" ]; then
    say "Checking everything"
    bash "$HERE/doctor.sh" || true
  fi
  say "Done: NOVA plate solves with $([ "$solver" = asterion ] && echo Asterion || echo ASTAP)."
  exit 0
fi

if [ "$family" = arch ]; then setup_arch; else setup_apt; fi

if [ "$minimal" = no ]; then # Avahi, Bluetooth and the time servers
say "Network names"
sudo systemctl enable --now avahi-daemon

# Bluetooth, for ZWO mounts connected without their USB cable (Mount panel: Connection > Bluetooth). Arch leaves
# BlueZ off after installing it.
say "Bluetooth"
sudo systemctl enable --now bluetooth || echo "Bluetooth didn't start (no Bluetooth adapter?): ZWO mounts can still use their USB cable."

# Ubuntu's chrony only trusts its secure (NTS) time servers, which need TCP port 4460 as well as UDP 123: many home
# routers and networks block one, and then the clock is never set. Add the ordinary public servers as a fallback,
# used only while no secure one answers (authselectmode prefer).
if [ -d /etc/chrony/sources.d ] && grep -qs ' nts' /etc/chrony/sources.d/*.sources; then
  say "Time servers (a fallback for networks that block Ubuntu's secure ones)"
  [ -f /etc/chrony/sources.d/nova.sources ] || echo "pool pool.ntp.org iburst" | sudo tee /etc/chrony/sources.d/nova.sources >/dev/null
  if [ -d /etc/chrony/conf.d ] && ! grep -qs '^authselectmode' /etc/chrony/conf.d/*.conf /etc/chrony/chrony.conf; then
    echo "authselectmode prefer" | sudo tee /etc/chrony/conf.d/nova.conf >/dev/null
  fi
  sudo systemctl try-restart chrony || true
fi
fi # not --minimal

# --- NOVA itself ---
settings_before_install
if [ "$build" = yes ]; then
  if ! has dotnet || ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
    echo "Building NOVA needs the .NET 10 SDK: https://learn.microsoft.com/dotnet/core/install/linux" >&2
    echo "Install it, then run: deploy/setup.sh --build (or skip --build to download a ready-made release)." >&2
    exit 1
  fi
  say "Building NOVA"
  "$HERE/publish.sh" "$rid"
  sudo "$HERE/install.sh" "$(dirname "$HERE")/out/$rid"
elif [ "$keep_build" = yes ]; then
  say "NOVA"
  echo "NOVA here was built from its source, so setup leaves it as it is. To rebuild it from a copy of the source:"
  echo "deploy/setup.sh --build (or deploy/publish.sh, then deploy/install.sh). To switch to the latest release: nova update"
else
  if [ "$public" = no ] && ! gh auth status >/dev/null 2>&1; then
    say "Sign in to GitHub (NOVA's repository is private for now)"
    gh auth login
  fi
  updater="$HERE/update.sh"
  if [ ! -f "$updater" ]; then
    updater="$work/update.sh"
    curl -fsSL -o "$updater" "https://raw.githubusercontent.com/$REPO/main/deploy/update.sh"
  fi
  say "NOVA"
  bash "$updater" ${release_file:+--file "$release_file"}
fi

point_nova_at_solver
switch_indi
switch_phd2
# The check that keeps <name>.local, which install.sh doesn't touch when that version was installed already.
if [ "$minimal" = yes ]; then
  sudo systemctl disable --now nova-mdns.timer >/dev/null 2>&1 || true
elif [ "$system_choice" = full ] && [ -f /opt/nova/units/nova-mdns.timer ]; then
  sudo install -m 644 /opt/nova/units/nova-mdns.timer /opt/nova/units/nova-mdns.service /etc/systemd/system/
  sudo systemctl daemon-reload
  sudo systemctl enable --now nova-mdns.timer >/dev/null 2>&1 || true
fi

if [ -f "$HERE/doctor.sh" ]; then
  say "Checking everything"
  bash "$HERE/doctor.sh" || true
fi
if [ "$family" = arch ] && [ ! -d /usr/share/GSC ] && [ "$leave_indi$minimal" != yesyes ]; then
  echo
  echo "INDI's CCD Simulator draws no stars without the GSC catalog (real cameras don't need it). On Arch it's"
  echo "built by hand: see \"GSC by hand\" in docs/INSTALL.md."
fi
say "Done. Open http://$(uname -n).local:5000 from any computer on this network$([ "$minimal" = yes ] && echo " (or this computer's address, if it has no .local name)")."
if [ "$own_indi" = yes ]; then echo "NOVA uses your own INDI server ($(sed -n 's/^Nova__IndiHost=//p' /etc/nova/nova.env | tail -1):$(sed -n 's/^Nova__IndiPort=//p' /etc/nova/nova.env | tail -1)): choose the drivers there."
else echo "Choose your equipment's drivers in NOVA: Equipment → Drivers…"; fi
echo "From now on: nova update (newest release), nova doctor (checks everything), nova setup (adds drivers), nova help"
[ "$phd2" = yes ] && echo "PHD2 needs one-time setup on its screen (NOVA's Guiding tab): its equipment, and Tools → Enable Server."
if [ "$phd2_failed" = yes ]; then
  echo
  echo "PHD2 isn't installed: its AUR package didn't install, which happens for a while after some Arch updates."
  echo "Everything else is, and NOVA's own guider needs nothing more. To try PHD2 again later: nova setup"
fi
exit 0
