# Security policy

PassSecure is **beta** software that protects files with cryptography. Reports are very welcome.

## Reporting a vulnerability

Please **do not open a public issue** for a security problem. Use GitHub's
[private vulnerability reporting](../../security/advisories/new) on this repository instead.
Include the version, the operating system and the steps to reproduce. You should get an answer within
7 days.

## Scope

In scope: the cryptographic core (`src/PassSecure2.Core`), the Windows app (`src/PassSecure2.App`), the
Linux app and scripts (`src/PassSecure2.Linux`, `linux/`), and the release files.

Known limits (not vulnerabilities, documented in the README):
- files are decrypted on disk while a folder is open;
- auto-lock needs the app to be running;
- someone with disk access can delete protected files;
- file count and approximate sizes are visible;
- the bundled word list is encrypted with a key that is in the source code; the recovery words stay
  secure because each word includes a random draw over the whole list.

## Design summary

AES-256-GCM per file (HKDF subkey), a random 256-bit folder key wrapped by Argon2id (1 GB, t=4, p=4)
of the password and of the 12 recovery words, ML-DSA-65 signatures on metadata, and an
X25519 + ML-KEM-768 public key so the app can lock without the password. Primitives come from
BouncyCastle, Konscious Argon2 and .NET. Details in `docs/TECNICO.pt-BR.md`.

## Status

The project has had internal security reviews only. An independent audit has not been done yet, and
the executables are not code-signed yet.
