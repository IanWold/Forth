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

  name="ians-forth-$os-$arch"
  releases="https://github.com/IanWold/Forth/releases"

  if [ -n "${IANS_FORTH_VERSION:-}" ]; then
    url="$releases/download/$IANS_FORTH_VERSION/$name.tar.gz"
  else
    url="$releases/latest/download/$name.tar.gz"
  fi

  dir="${IANS_FORTH_INSTALL_DIR:-$HOME/.local/bin}"
  mkdir -p "$dir"
  dir="$(cd "$dir" && pwd)"

  temp="$(mktemp -d "$dir/.ians-forth-XXXXXX")"
  trap 'rm -rf "$temp"' EXIT
  trap 'exit 1' HUP INT TERM

  echo "Downloading $url"
  curl -fsSL "$url" -o "$temp/ians-forth.tar.gz" || fail "could not download Ian's Forth"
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
