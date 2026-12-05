#!/usr/bin/env bash
# Gera release/PassSecure-linux-x64.tar.gz a partir de linux/publish/PassSecure (rode antes linux/build.sh).
set -euo pipefail
cd "$(dirname "$0")/.."
VERSION="$(grep -oP '(?<=<Version>)[^<]+' src/PassSecure2.Linux/PassSecure2.Linux.csproj)"
[ -x linux/publish/PassSecure ] || { echo "Rode antes: bash linux/build.sh"; exit 1; }
NAME="PassSecure-$VERSION-linux-x64"
STAGE="$(mktemp -d)"
DEST="$STAGE/$NAME"
mkdir -p "$DEST/linux/publish" "$DEST/src/PassSecure2.Linux/Assets" "$DEST/licenses"
cp linux/install.sh linux/uninstall.sh linux/passsecure.desktop.in linux/LEIA-ME.md "$DEST/linux/"
cp -r linux/nautilus linux/hypr "$DEST/linux/"
install -m 755 linux/publish/PassSecure "$DEST/linux/publish/PassSecure"
cp src/PassSecure2.Linux/Assets/passsecure.png "$DEST/src/PassSecure2.Linux/Assets/"
cp LICENSE THIRD_PARTY_NOTICES.md README.md README.pt-BR.md README.es.md "$DEST/"
cp licenses/* "$DEST/licenses/"
mkdir -p release
tar -C "$STAGE" --owner=0 --group=0 --numeric-owner -czf "release/PassSecure-linux-x64.tar.gz" "$NAME"
rm -rf "$STAGE"
( cd release && sha256sum PassSecure-linux-x64.tar.gz > SHA256SUMS-linux.txt )
echo "Pronto: release/PassSecure-linux-x64.tar.gz ($VERSION)"
cat release/SHA256SUMS-linux.txt
