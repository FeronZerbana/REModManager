#!/usr/bin/env bash
set -euo pipefail

INSTALL_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/REModManager"
BIN_DIR="$HOME/.local/bin"
APP_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
DESKTOP_FILE="$APP_DIR/remodmanager.desktop"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [[ "${1:-}" == "--uninstall" ]]; then
  rm -rf "$INSTALL_DIR"
  rm -f "$BIN_DIR/remodmanager" "$BIN_DIR/rescript" "$DESKTOP_FILE"
  echo "REModManager removed."
  exit 0
fi

mkdir -p "$INSTALL_DIR" "$BIN_DIR" "$APP_DIR"
rm -rf "$INSTALL_DIR"/*
cp -a "$SCRIPT_DIR"/. "$INSTALL_DIR"/
chmod +x "$INSTALL_DIR/REModManager" "$INSTALL_DIR/rescript"

ln -sf "$INSTALL_DIR/REModManager" "$BIN_DIR/remodmanager"
ln -sf "$INSTALL_DIR/rescript" "$BIN_DIR/rescript"

cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Name=REModManager
Comment=Desktop Mod Manager for MTFramework Resident Evil Games
Exec=$INSTALL_DIR/REModManager %f
Terminal=false
Categories=Game;Utility;
MimeType=application/x-rescript;
EOF

echo "Installed REModManager to $INSTALL_DIR"
echo "Linked commands in $BIN_DIR: remodmanager, rescript"
echo "Desktop entry written to $DESKTOP_FILE"
if [[ ":$PATH:" != *":$BIN_DIR:"* ]]; then
  echo "Note: add $BIN_DIR to your PATH to call 'rescript' from any terminal."
fi
