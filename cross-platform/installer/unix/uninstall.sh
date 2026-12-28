#!/bin/sh
set -eu
dest=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd -P) || exit 1
[ -f "$dest/common.sh" ] && [ ! -L "$dest/common.sh" ] || exit 1
. "$dest/common.sh"
[ "$#" -eq 0 ] || die 'Run uninstall.sh without arguments from the installed preview directory.'
ensure_nonroot
[ "$(basename -- "$dest")" = "$release_dir" ] || die 'Not an installation directory.'
marker="$dest/.coopharbor-preview-install"
path_is_regular "$marker" || die 'No installation marker; refusing to remove anything.'
verify_package "$dest"
rid=$(cat "$dest/platform.txt")
expected=$(printf 'CoopHarbor preview 0.1.2-cp\n%s\n%s\n' "$rid" "$(sha_file "$dest/SHA256SUMS")")
[ "$(cat "$marker")" = "$expected" ] || die 'Installation marker mismatch.'
# Exactly the owned, verified files, never recursive deletion.
for f in $files SHA256SUMS .coopharbor-preview-install; do rm -- "$dest/$f" || die "Uninstall interrupted; inspect $dest"; done
if rmdir -- "$dest" 2>/dev/null; then printf '%s\n' 'Preview removed.'
else printf '%s\n' "Preview files removed; other user files preserved in $dest"; fi
