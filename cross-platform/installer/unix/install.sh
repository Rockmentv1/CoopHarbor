#!/bin/sh
set -eu
src=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd -P) || exit 1
[ -f "$src/common.sh" ] && [ ! -L "$src/common.sh" ] || exit 1
. "$src/common.sh"
usage() {
 printf '%s\n' 'CoopHarbor CrossPlatform 0.1.2-cp — planner preview, not a game host.' \
  'Usage: ./install.sh [--check | --parent EXISTING_DIRECTORY]' \
  'Default: $HOME/.local/share/coopharbor-preview-0.1.2-cp' \
  'Requires ASP.NET Core Runtime 10.0 for the matching OS/CPU.' \
  'No service, network, download, firewall change, or game install is performed.'
}
if [ "$#" -eq 1 ] && [ "$1" = "--help" ]; then usage; exit 0; fi
ensure_nonroot
verify_package "$src"
rid=$(check_platform "$src")
check_runtime
if [ "$#" -eq 1 ] && [ "$1" = "--check" ]; then printf 'PASS: files, OS/CPU (%s), and ASP.NET runtime prerequisites.\n' "$rid"; exit 0; fi
if [ "$#" -eq 0 ]; then
 [ -n "$HOME" ] || die 'HOME required.'
 home=$(CDPATH= cd -- "$HOME" && pwd -P) || die 'Cannot resolve home.'
 [ "$home" != / ] || die 'Invalid home.'
 parent="$home/.local"
 [ ! -L "$parent" ] || die 'Default .local directory is a symbolic link; use --parent.'
 [ -d "$parent" ] || mkdir -m 700 -- "$parent" || die 'Cannot create ~/.local.'
 parent="$parent/share"
 [ ! -L "$parent" ] || die 'Default share directory is a symbolic link; use --parent.'
 [ -d "$parent" ] || mkdir -m 700 -- "$parent" || die 'Cannot create ~/.local/share.'
elif [ "$#" -eq 2 ] && [ "$1" = "--parent" ]; then
 [ -d "$2" ] && [ ! -L "$2" ] || die 'Choose an existing real directory.'
 parent=$(CDPATH= cd -- "$2" && pwd -P) || die 'Cannot resolve chosen directory.'
else usage; exit 2; fi
case "$parent" in /|/bin|/bin/*|/sbin|/sbin/*|/etc|/etc/*|/usr|/usr/*|/boot|/boot/*|/dev|/dev/*|/proc|/proc/*|/sys|/sys/*|/System|/System/*) die 'Refusing a system directory.';; esac
dest="$parent/$release_dir"
[ ! -e "$dest" ] && [ ! -L "$dest" ] || die "Destination already exists; no files changed: $dest"
mkdir -m 700 -- "$dest" || die 'Cannot reserve new installation directory.'
# On failure leave incomplete directory intact for inspection.
for f in $files SHA256SUMS; do
 cp -p -- "$src/$f" "$dest/$f" || die "Copy failed; inspect incomplete directory: $dest"
done
chmod 700 -- "$dest/install.sh" "$dest/uninstall.sh" "$dest/coopharbor-preview" || die 'Cannot mark launchers executable.'
verify_package "$dest"
printf 'CoopHarbor preview 0.1.2-cp\n%s\n%s\n' "$rid" "$(sha_file "$dest/SHA256SUMS")" > "$dest/.coopharbor-preview-install"
printf 'Installed read-only preview: %s\n' "$dest"
printf 'Run diagnostics: "%s/coopharbor-preview" diagnose\n' "$dest"
printf 'Optional local planner: "%s/coopharbor-preview" serve 5089\n' "$dest"
printf 'Open http://127.0.0.1:5089 only after running the above; Ctrl+C stops it.\n'
printf 'Uninstall: "%s/uninstall.sh"\n' "$dest"
