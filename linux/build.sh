#!/usr/bin/env bash
# PassSecure para Linux (Omarchy): roda os testes e, só se passarem, gera linux/publish/PassSecure.
set -euo pipefail
cd "$(dirname "$0")/.."
LOG=linux/build-log.txt

echo "=== PassSecure (Linux): testar e gerar o executável ==="
if ! command -v dotnet >/dev/null 2>&1 || [ -z "$(dotnet --list-sdks 2>/dev/null)" ]; then
  echo
  echo "O .NET SDK não está instalado. Instale com:"
  echo "    sudo pacman -S --needed dotnet-sdk"
  echo "Depois rode este script de novo."
  exit 1
fi

echo "[1/3] Rodando os testes... (resultado em $LOG)"
# Os testes são feitos para .NET 10; se o SDK instalado for mais novo, roda neles mesmo assim.
if ! DOTNET_ROLL_FORWARD=Major dotnet test tests/PassSecure2.Core.Tests -c Release > "$LOG" 2>&1; then
  tail -n 40 "$LOG"
  echo
  echo "OS TESTES FALHARAM. Nada foi gerado. Avise o Claude: o erro está em $LOG"
  exit 1
fi
grep -E "Passed!|Failed!|Aprovado!|Com falha!" "$LOG" || true

echo "[2/3] Checando vulnerabilidades conhecidas nas bibliotecas..."
DOTNET_CLI_UI_LANGUAGE=en dotnet list src/PassSecure2.Linux package --vulnerable --include-transitive > linux/vuln-log.txt 2>&1 || true
if grep -q "has the following vulnerable packages" linux/vuln-log.txt; then
  cat linux/vuln-log.txt
  echo "ATENÇÃO: há biblioteca com vulnerabilidade conhecida. Avise o Claude: detalhes em linux/vuln-log.txt"
fi

echo "[3/3] Gerando linux/publish/PassSecure ..."
if ! dotnet publish src/PassSecure2.Linux -c Release -r linux-x64 --self-contained true \
     -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
     -o linux/publish >> "$LOG" 2>&1; then
  tail -n 40 "$LOG"
  echo
  echo "A GERAÇÃO DO EXECUTÁVEL FALHOU. Avise o Claude: o erro está em $LOG"
  exit 1
fi
echo
echo "PRONTO: linux/publish/PassSecure. Para instalar: ./linux/install.sh"
