#!/usr/bin/env python3
"""Criptografa a lista de palavras para dentro do app.

Uso:  python tools/encrypt_wordlist.py wordlist-source/words.txt src/PassSecure2.Core/Resources/words.bin
Requer: pip install cryptography
Os fragmentos abaixo precisam ser IGUAIS aos de src/PassSecure2.Core/Rules/WordList.cs.
"""
import hashlib, os, sys
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

F1 = bytes.fromhex("c1e9a8fb3e485566fb4fec8a374d7bbc")
F2 = bytes.fromhex("d85cfcdaa4df563b583fb0bf1e66c37a")
F3 = bytes.fromhex("73cb0892c49ec4b9eaacb32facd09f5d")

def key():
    mixed = bytes(a ^ b for a, b in zip(F1, F2))
    return hashlib.sha256(b"PassSecure2/wordlist/v1" + mixed + F3).digest()

def main(src, dst):
    seen, words = set(), []
    for raw in open(src, encoding="utf-8").read().replace(",", "\n").split():
        w = raw.strip().lower()
        if w and w not in seen:
            seen.add(w); words.append(w)
    nonce = os.urandom(12)
    data = AESGCM(key()).encrypt(nonce, "\n".join(words).encode("utf-8"), b"PassSecure2/wordlist/v1")
    open(dst, "wb").write(nonce + data)
    print(f"{len(words)} palavras unicas gravadas em {dst}")

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
