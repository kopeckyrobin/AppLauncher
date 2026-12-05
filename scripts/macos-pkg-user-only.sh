#!/bin/sh
# Upraví Velopack .pkg tak, aby šel nainstalovat jen pro aktuálního uživatele (~/Applications).
#
# Při instalaci "pro všechny uživatele" do /Applications patří bundle rootovi a aplikace
# by se pak nemohla sama aktualizovat (Velopack přepisuje .app bez administrátorských práv).
#
# Použití: scripts/macos-pkg-user-only.sh releases/AppLauncher-osx-Setup.pkg
set -eu

pkg="$1"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

pkgutil --expand "$pkg" "$work/expanded"
sed -i '' 's/enable_localSystem="true"/enable_localSystem="false"/' "$work/expanded/Distribution"

if ! grep -q 'enable_localSystem="false"' "$work/expanded/Distribution"; then
  echo "Distribution v $pkg nemá očekávaný tvar, úprava se nepovedla." >&2
  exit 1
fi

pkgutil --flatten "$work/expanded" "$work/patched.pkg"
mv "$work/patched.pkg" "$pkg"
echo "Upraveno: $pkg (instalace jen do ~/Applications)"
