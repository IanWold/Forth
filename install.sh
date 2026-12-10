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
    *) fail "Forth has no build for $(uname -s)" ;;
  esac

  case "$(uname -m)" in
    x86_64 | amd64) arch=x64 ;;
    aarch64 | arm64) arch=arm64 ;;
    *) fail "Forth has no build for $(uname -m) processors" ;;
  esac

  name="forth-$os-$arch"
  releases="https://github.com/IanWold/Forth/releases"

  if [ -n "${FORTH_VERSION:-}" ]; then
    url="$releases/download/$FORTH_VERSION/$name.tar.gz"
  else
    url="$releases/latest/download/$name.tar.gz"
  fi

  dir="${FORTH_INSTALL_DIR:-$HOME/.local/bin}"
  mkdir -p "$dir"
  dir="$(cd "$dir" && pwd)"

  temp="$(mktemp -d "$dir/.forth-XXXXXX")"
  trap 'rm -rf "$temp"' EXIT
  trap 'exit 1' HUP INT TERM

  echo "Downloading $url"
  curl -fsSL "$url" -o "$temp/forth.tar.gz" || fail "could not download Forth"
  tar -xzf "$temp/forth.tar.gz" -C "$temp"

  "$temp/$name/Forth" </dev/null >/dev/null 2>&1 || fail "the $os-$arch build of Forth does not run on this system"

  mv -f "$temp/$name/Forth" "$dir/forth"
  echo "Installed $dir/forth"

  case ":$PATH:" in
    *":$dir:"*)
      echo "To start it, run: forth"
      return
      ;;
  esac

  case "$os ${SHELL:-}" in
    *zsh) profile="${ZDOTDIR:-$HOME}/.zshrc" ;;
    osx*bash) profile="$HOME/.bash_profile" ;;
    *bash) profile="$HOME/.bashrc" ;;
    *)
      echo "To start it, add $dir to your PATH and run: forth"
      return
      ;;
  esac

  line="export PATH=\"$dir:\$PATH\""

  if ! grep -qsF "$line" "$profile"; then
    printf '\n%s\n' "$line" >> "$profile"
    echo "Added $dir to your PATH in $profile"
  fi

  echo "To start it, open a new terminal and run: forth"
}

main
