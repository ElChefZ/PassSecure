#!/usr/bin/env bash
# Installs PassSecure for the current user on Omarchy (everything stays in your home folder, no sudo).
set -euo pipefail
cd "$(dirname "$0")"
BIN="$HOME/.local/bin/passsecure"
APPS="$HOME/.local/share/applications"
ICON_DIR="$HOME/.local/share/icons/hicolor/512x512/apps"
NAUTILUS_EXT="$HOME/.local/share/nautilus-python/extensions"
HYPR="$HOME/.config/hypr"

[ -x publish/PassSecure ] || { echo "Run bash linux/build.sh first."; exit 1; }

# Se estiver rodando, sai pelo próprio app (tranca as pastas abertas antes).
if pgrep -x -r D,R,S,T "passsecure|PassSecure" >/dev/null 2>&1; then
  echo "PassSecure is running. Quit it from its tray icon (Exit), then run this script again."
  exit 1
fi

mkdir -p "$(dirname "$BIN")" "$APPS" "$ICON_DIR" "$NAUTILUS_EXT"
install -m 755 publish/PassSecure "$BIN"
install -m 644 ../src/PassSecure2.Linux/Assets/passsecure.png "$ICON_DIR/passsecure.png"

# Atalho no menu de aplicativos.
sed "s|@BIN@|$BIN|g" passsecure.desktop.in > "$APPS/passsecure.desktop"
chmod 644 "$APPS/passsecure.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$APPS" >/dev/null 2>&1 || true
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q "$HOME/.local/share/icons/hicolor" 2>/dev/null || true

# Menu de botão direito no Nautilus ("PassSecure: abrir com senha" / "trancar agora").
sed "s|@BIN@|$BIN|g" nautilus/passsecure.py > "$NAUTILUS_EXT/passsecure.py"

# Regra do Hyprland: janelas do PassSecure flutuam centralizadas (em vez de ocupar meia tela).
if [ -f "$HYPR/hyprland.lua" ]; then
  install -m 644 hypr/passsecure.lua "$HYPR/passsecure.lua"
  if ! grep -q 'hypr.passsecure' "$HYPR/hyprland.lua"; then
    printf '\n-- PassSecure: janelas flutuantes (removido pelo uninstall.sh)\npcall(require, "hypr.passsecure")\n' >> "$HYPR/hyprland.lua"
  fi
else
  echo "Note: ~/.config/hypr/hyprland.lua not found; window rule not installed."
fi

nautilus -q >/dev/null 2>&1 || true   # recarrega o Nautilus para ele ver a extensão
echo "Installed to $BIN."
echo "Open it from the app launcher (PassSecure) or run: passsecure"
