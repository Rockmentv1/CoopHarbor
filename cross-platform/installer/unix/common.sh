# CoopHarbor 0.1.2-cp read-only planner preview.
set -eu
umask 077
export LC_ALL=C
release_dir=coopharbor-preview-0.1.2-cp
files='CoopHarbor.CrossPlatform.dll CoopHarbor.CrossPlatform.deps.json CoopHarbor.CrossPlatform.runtimeconfig.json CoopHarbor.CrossPlatform.staticwebassets.endpoints.json README.md LICENSE platform.txt install.sh uninstall.sh coopharbor-preview common.sh'
die() { printf 'CoopHarbor: %s\n' "$*" >&2; exit 1; }
path_is_regular() { [ -f "$1" ] && [ ! -L "$1" ]; }
ensure_nonroot() { [ "$(id -u)" != 0 ] || die 'Run as your regular user, without sudo/root.'; }
sha_file() {
  if command -v sha256sum >/dev/null 2>&1; then
    sha256sum "$1" | awk '{print $1}'
  elif command -v shasum >/dev/null 2>&1; then
    shasum -a 256 "$1" | awk '{print $1}'
  else die 'SHA-256 tool missing (sha256sum or shasum).'; fi
}
verify_package() {
  path_is_regular "$1/SHA256SUMS" || die 'Missing or unsafe SHA256SUMS.'
  count=$(wc -l < "$1/SHA256SUMS" | tr -d '[:space:]')
  expected=$(printf '%s\n' $files | wc -l | tr -d '[:space:]')
  [ "$count" = "$expected" ] || die 'Unexpected manifest file count.'
  for f in $files; do
    path_is_regular "$1/$f" || die "Missing or unsafe package file: $f"
    expected_hash=$(awk -v name="$f" 'NF==2 && $2==name && $1 ~ /^[0-9a-f]+$/ && length($1)==64 {print $1}' "$1/SHA256SUMS")
    [ "$(printf '%s' "$expected_hash" | wc -c | tr -d '[:space:]')" -eq 64 ] || die "Invalid manifest entry: $f"
    [ "$(sha_file "$1/$f")" = "$expected_hash" ] || die "SHA-256 mismatch: $f"
  done
}
check_platform() {
  rid=$(cat "$1/platform.txt")
  os=$(uname -s); cpu=$(uname -m)
  case "$os:$cpu:$rid" in
    Linux:x86_64:linux-x64|Linux:aarch64:linux-arm64|Linux:arm64:linux-arm64|Darwin:x86_64:osx-x64|Darwin:arm64:osx-arm64) ;;
    *) die "Wrong package for $os/$cpu ($rid). Choose the matching OS/CPU archive." ;;
  esac
  printf '%s\n' "$rid"
}
check_runtime() {
  command -v dotnet >/dev/null 2>&1 || die 'Install ASP.NET Core Runtime 10.0 for your OS and CPU first: https://dotnet.microsoft.com/download/dotnet/10.0'
  runtime_info=$(dotnet --info 2>/dev/null) || die 'dotnet --info failed.'
  case "$rid" in *-x64) required_arch=x64;; *-arm64) required_arch=arm64;; *) die 'Invalid runtime target.';; esac
  printf '%s\n' "$runtime_info" | grep -Eq "^[[:space:]]*Architecture:[[:space:]]*$required_arch[[:space:]]*$" || die "Install the matching $required_arch ASP.NET Core Runtime, not a translated runtime."
  runtime_list=$(dotnet --list-runtimes 2>/dev/null) || die 'dotnet --list-runtimes failed.'
  printf '%s\n' "$runtime_list" | grep -Eq '^Microsoft\.NETCore\.App 10\.0\.[0-9]+ ' || die 'Microsoft.NETCore.App 10.0 is required.'
  printf '%s\n' "$runtime_list" | grep -Eq '^Microsoft\.AspNetCore\.App 10\.0\.[0-9]+ ' || die 'Microsoft.AspNetCore.App 10.0 is required (ASP.NET Core Runtime).'
}
