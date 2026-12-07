#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WINEPREFIX="${WINEPREFIX:-$ROOT_DIR/.wine}"
CONFIG="Release"
DO_BUILD=1
APP_ARGS=()

while [[ $# -gt 0 ]]; do
  case "$1" in
    --debug)
      CONFIG="Debug"
      shift
      ;;
    --release)
      CONFIG="Release"
      shift
      ;;
    --no-build)
      DO_BUILD=0
      shift
      ;;
    --init-wine)
      rm -rf "$WINEPREFIX"
      shift
      ;;
    --)
      shift
      APP_ARGS+=("$@")
      break
      ;;
    *)
      APP_ARGS+=("$1")
      shift
      ;;
  esac
done

export WINEPREFIX
export WINEARCH=win64
export WINEDEBUG="${WINEDEBUG:--all}"
export __GLX_VENDOR_LIBRARY_NAME="${__GLX_VENDOR_LIBRARY_NAME:-mesa}"

if ! command -v wine >/dev/null 2>&1; then
  echo "Error: 'wine' is not installed. On Arch Linux, run: paru -S wine winetricks" >&2
  exit 1
fi

# One-time Wine prefix initialization (includes corefonts required by WPF text shaping)
if [[ ! -f "$WINEPREFIX/.tdcad_ready" ]]; then
  echo "Initializing Wine prefix at $WINEPREFIX ..."
  WINEDLLOVERRIDES="mscoree,mshtml=" wineboot --init
  wineserver -w

  mkdir -p "$WINEPREFIX/drive_c/windows/Fonts"
  for f in \
    /usr/share/fonts/noto/NotoSans-Regular.ttf \
    /usr/share/fonts/noto/NotoSans-Bold.ttf \
    /usr/share/fonts/noto/NotoSans-Italic.ttf \
    /usr/share/fonts/noto/NotoSansSymbols-Regular.ttf \
    /usr/share/fonts/noto/NotoSansSymbols2-Regular.ttf \
    /usr/share/fonts/TTF/JetBrainsMono-Regular.ttf \
    /usr/share/fonts/TTF/JetBrainsMono-Bold.ttf; do
    [[ -f "$f" ]] && cp -n "$f" "$WINEPREFIX/drive_c/windows/Fonts/" || true
  done

  if command -v winetricks >/dev/null 2>&1; then
    echo "Installing corefonts into Wine prefix..."
    winetricks -q corefonts
  else
    echo "Warning: 'winetricks' not found; WPF requires Windows corefonts (paru -S winetricks)." >&2
  fi

  touch "$WINEPREFIX/.tdcad_ready"
fi

PUBLISH_DIR="$ROOT_DIR/src/Tdcad.App/bin/$CONFIG/net10.0-windows/win-x64/publish"
EXE_PATH="$PUBLISH_DIR/Tdcad.App.exe"

if [[ "$DO_BUILD" -eq 1 || ! -f "$EXE_PATH" ]]; then
  echo "Publishing Tdcad.App ($CONFIG, win-x64, self-contained)..."
  dotnet publish "$ROOT_DIR/src/Tdcad.App/Tdcad.App.csproj" \
    -c "$CONFIG" \
    -r win-x64 \
    --self-contained true
fi

echo "Launching TDCAD under Wine..."
exec wine "$EXE_PATH" "${APP_ARGS[@]}"
