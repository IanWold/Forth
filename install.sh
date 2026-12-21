#!/bin/sh
set -eu

fail() {
  echo "error: $1" >&2
  exit 1
}

main() {
  case "$(uname -s)" in
    Linux) os=linux ;;
    Darwin) os=osx ;;
    *) fail "Ian's Forth has no build for $(uname -s)" ;;
  esac

  case "$(uname -m)" in
    x86_64 | amd64) arch=x64 ;;
    aarch64 | arm64) arch=arm64 ;;
    *) fail "Ian's Forth has no build for $(uname -m) processors" ;;
  esac

  if command -v sha256sum >/dev/null 2>&1; then
    sha256="sha256sum"
  elif command -v shasum >/dev/null 2>&1; then
    sha256="shasum -a 256"
  else
    fail "checking the download needs sha256sum or shasum, and neither is installed"
  fi

  name="ians-forth-$os-$arch"
  releases="${IANS_FORTH_RELEASES:-https://github.com/IanWold/Forth/releases}"

  if [ -n "${IANS_FORTH_VERSION:-}" ]; then
    download="$releases/download/$IANS_FORTH_VERSION"
  else
    download="$releases/latest/download"
  fi

  url="$download/$name.tar.gz"

  dir="${IANS_FORTH_INSTALL_DIR:-$HOME/.local/bin}"
  mkdir -p "$dir"
  dir="$(cd "$dir" && pwd)"

  temp="$(mktemp -d "$dir/.ians-forth-XXXXXX")"
  trap 'rm -rf "$temp"' EXIT
  trap 'exit 1' HUP INT TERM

  echo "Downloading $url"
  curl -fsSL "$url" -o "$temp/ians-forth.tar.gz" || fail "could not download Ian's Forth"
  curl -fsSL "$download/SHA256SUMS" -o "$temp/SHA256SUMS" || fail "could not download SHA256SUMS, so $name.tar.gz could not be checked"

  expected="$(awk -v file="$name.tar.gz" '$2 == file || $2 == "*" file { print $1; exit }' "$temp/SHA256SUMS")"
  [ -n "$expected" ] || fail "SHA256SUMS has no checksum for $name.tar.gz"

  actual="$($sha256 <"$temp/ians-forth.tar.gz")"
  [ "${actual%% *}" = "$expected" ] || fail "$name.tar.gz does not match its checksum in SHA256SUMS"

  tar -xzf "$temp/ians-forth.tar.gz" -C "$temp"

  if ! error="$("$temp/$name/ians-forth" </dev/null 2>&1 >/dev/null)"; then
    fail "the $os-$arch build of Ian's Forth does not run on this system${error:+: $error}"
  fi

  mv -f "$temp/$name/ians-forth" "$dir/ians-forth"
  echo "Installed $dir/ians-forth"

  case ":$PATH:" in
    *":$dir:"*)
      echo "To start it, run: ians-forth"
      return
      ;;
  esac

  case "$os ${SHELL:-}" in
    *zsh) profile="${ZDOTDIR:-$HOME}/.zshrc" ;;
    osx*bash) profile="$HOME/.bash_profile" ;;
    *bash) profile="$HOME/.bashrc" ;;
    *)
      echo "To start it, add $dir to your PATH and run: ians-forth"
      return
      ;;
  esac

  line="export PATH=\"$dir:\$PATH\""

  if ! grep -qsF "$line" "$profile"; then
    printf '\n%s\n' "$line" >> "$profile"
    echo "Added $dir to your PATH in $profile"
  fi

  echo "To start it, open a new terminal and run: ians-forth"
}

main
