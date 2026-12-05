#!/usr/bin/env bash
# PassSecure para Linux (Omarchy): roda os testes e, só se passarem, gera linux/publish/PassSecure.
set -euo pipefail
cd "$(dirname "$0")/.."
LOG=linux/build-log.txt

echo "=== PassSecure (Linux): test and build ==="
if ! command -v dotnet >/dev/null 2>&1 || [ -z "$(dotnet --list-sdks 2>/dev/null)" ]; then
  echo
  echo "The .NET SDK is not installed. Install it with:"
  echo "    sudo pacman -S --needed dotnet-sdk"
  echo "Then run this script again."
  exit 1
fi

echo "[1/3] Running tests... (log in $LOG)"
# Os testes são feitos para .NET 10; se o SDK instalado for mais novo, roda neles mesmo assim.
if ! DOTNET_ROLL_FORWARD=Major dotnet test tests/PassSecure2.Core.Tests -c Release > "$LOG" 2>&1; then
  tail -n 40 "$LOG"
  echo
  echo "TESTS FAILED. Nothing was built. Details in $LOG"
  exit 1
fi
grep -E "Passed!|Failed!|Aprovado!|Com falha!" "$LOG" || true

echo "[2/3] Checking libraries for known vulnerabilities..."
DOTNET_CLI_UI_LANGUAGE=en dotnet list src/PassSecure2.Linux package --vulnerable --include-transitive > linux/vuln-log.txt 2>&1 || true
if grep -q "has the following vulnerable packages" linux/vuln-log.txt; then
  cat linux/vuln-log.txt
  echo "WARNING: a library has a known vulnerability. Details in linux/vuln-log.txt"
fi

echo "[3/3] Building linux/publish/PassSecure ..."
if ! dotnet publish src/PassSecure2.Linux -c Release -r linux-x64 --self-contained true \
     -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
     -o linux/publish >> "$LOG" 2>&1; then
  tail -n 40 "$LOG"
  echo
  echo "BUILD FAILED. Details in $LOG"
  exit 1
fi
echo
echo "DONE: linux/publish/PassSecure. To install: bash linux/install.sh"
