#!/usr/bin/env bash
# Remove o PassSecure do usuário. NÃO mexe nas pastas protegidas nem na identidade do aparelho
# (~/.local/share/PassSecure2 e a chave no chaveiro): sem elas, abrir pastas trancadas fica mais difícil.
set -euo pipefail
HYPR="$HOME/.config/hypr"
if pgrep -x -r D,R,S,T "passsecure|PassSecure" >/dev/null 2>&1; then
  echo "Feche o PassSecure pela bandeja (Sair) antes, para ele trancar as pastas abertas."
  exit 1
fi
rm -f "$HOME/.local/bin/passsecure" \
      "$HOME/.local/share/applications/passsecure.desktop" \
      "$HOME/.local/share/icons/hicolor/512x512/apps/passsecure.png" \
      "$HOME/.local/share/nautilus-python/extensions/passsecure.py" \
      "$HYPR/passsecure.lua"
if [ -f "$HYPR/hyprland.lua" ]; then
  sed -i '/-- PassSecure: janelas flutuantes/d; /pcall(require, "hypr.passsecure")/d' "$HYPR/hyprland.lua"
fi
if [ -f "$HYPR/autostart.lua" ]; then
  sed -i '/-- PassSecure: iniciar com o sistema/d' "$HYPR/autostart.lua"
fi
nautilus -q >/dev/null 2>&1 || true
echo "PassSecure removido. Pastas protegidas e a identidade do aparelho foram mantidas."
