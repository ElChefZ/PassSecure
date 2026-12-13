<div align="center">

<img src="assets/logo.svg" alt="PassSecure" width="420">

### Lock a folder with a password. It opens when you need it and locks itself when you close it.

![Price: free](https://img.shields.io/badge/price-free-brightgreen) ![Status: beta](https://img.shields.io/badge/status-beta-orange) ![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue) ![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-16243f) ![Linux: Omarchy](https://img.shields.io/badge/Linux-Omarchy%204.5-16243f) ![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)

**🌐 English** · [Português (BR)](README.pt-BR.md) · [Español](README.es.md)


<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Download%20for%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Download for Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Download%20for%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Download for Linux Omarchy x64" height="40"></a>

</div>

> [!WARNING]
> **Beta software. Back up your files before protecting a folder.**
> PassSecure has passed its own test suite and an internal security review, but it has **not** had an independent audit yet. If you lose both the password and the 12 recovery words, **nobody can recover your files**, including the author. It is provided "as is", without warranty (see [LICENSE](LICENSE)).

**100% free and open source.** No ads, no account, no subscription, no paid tier. It works fully offline and sends nothing anywhere.

<p align="center">
<img src="assets/screenshots/01-main-window.png" alt="PassSecure main window" width="32%">
<img src="assets/screenshots/demo.gif" alt="PassSecure strength meter going from Weak to Very strong while typing" width="32%">
<img src="assets/screenshots/02-strength-meter.png" alt="Creating a password with the strength meter" width="32%">
</p>

## What it does

Pick a folder and set a password. PassSecure encrypts every file inside it and hides the names. After that:

- **Opening the folder** in File Explorer (Windows) or Folio / Nautilus (Linux) asks for the password and decrypts everything.
- **Closing the folder window** encrypts everything again. No password needed to lock.
- **New files** dropped into a locked folder are encrypted on their own within seconds.
- **Shutting down, sleeping or restarting** with the folder open locks it first.
- **Programs holding a file** (an open document, for example) are asked to close, so the file can be locked. Unsaved changes in them are lost; this can be turned off.
- **12 recovery words** open the folder if you forget the password. They are shown once.
- **English, Português and Español**: choose the language in the app (English by default).

Someone who copies the folder, or boots your PC from a USB stick, sees only files with random names and random-looking content.

## Download

<p align="center">
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Download%20for%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Download for Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Download%20for%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Download for Linux Omarchy x64" height="40"></a>
</p>

<sub>Free · Windows: 70 MB installer (Start menu shortcut + uninstaller; portable .exe also available) · Linux: 41 MB · older versions on the [Releases](../../releases) page</sub>

| System | File | Notes |
|---|---|---|
| Windows 10 / 11 (x64) | `PassSecure-Setup-0.9.2-beta-win-x64.exe` | **Recommended.** Installer: no admin needed, Start menu and optional desktop shortcut, optional start with Windows, uninstall from Settings → Apps. Your protected folders are never touched by uninstall. |
| Windows 10 / 11 (x64), portable | `PassSecure-win-x64.exe` | Single file, no install. The .exe is **not code-signed yet**, so SmartScreen may warn: *More info → Run anyway*. |
| Linux, Omarchy 4.5 (x64) | `PassSecure-linux-x64.tar.gz` | Extract and run `bash linux/install.sh`. Works with Folio (Omarchy's default file manager) and Nautilus; the right-click menu needs Nautilus + nautilus-python. See [linux/LEIA-ME.md](linux/LEIA-ME.md). |

Check the download against `SHA256SUMS.txt` in the release.

## Password rules

- At least **18 characters**, with **at least 12 letters and 6 digits**, in any order. Up to 64 characters; symbols and spaces are allowed.
- Obvious passwords (sequences like `12345`, keyboard rows, repeated characters) are refused.
- A strength meter warns about predictable choices, such as digits that look like a date.

## How it protects your files

| Layer | What it does |
|---|---|
| **AES-256-GCM** | Encrypts each file with its own subkey; any change or wrong key is detected |
| **Argon2id, 1 GB** | Turns the password (or the 12 words) into a key. Each guess costs 1 GB of memory, which makes GPU cracking slow |
| **Hidden names** | The real name, subfolder, date and attributes are stored *inside* the encrypted file; on disk it is just `a3f9….pss` |
| **X25519 + ML-KEM-768** | Hybrid post-quantum public key: lets the app lock the folder without the password |
| **ML-DSA-65** | Post-quantum signature on the folder metadata and on files locked by this device; tampered or planted files are quarantined |
| **Device key** | Kept by Windows DPAPI or the GNOME Keyring on Linux |

A random 256-bit folder key encrypts the files. That key is stored twice, wrapped by the password and by the recovery words, so either one opens the folder and neither is saved anywhere.

Cryptography comes from [BouncyCastle](https://www.bouncycastle.org/csharp/) (ML-KEM, ML-DSA, X25519), [Konscious Argon2](https://github.com/kmaragon/Konscious.Security.Cryptography) and .NET's AES-GCM. Nothing is homemade at the primitive level.

Technical details (in Portuguese): [docs/TECNICO.pt-BR.md](docs/TECNICO.pt-BR.md) · Security policy: [SECURITY.md](SECURITY.md)

## How it compares

| | **PassSecure** | VeraCrypt | Cryptomator | ZIP with password |
|---|---|---|---|---|
| Free and open source | ✅ | ✅ | ✅ (desktop) | ✅ |
| Works on a normal folder, no virtual drive | ✅ | ❌ volume to mount | ❌ vault drive to unlock | ⚠️ archive to extract |
| Locks itself when you close the folder window | ✅ | ❌ | ❌ | ❌ |
| Protects files dropped in later, automatically | ✅ | ✅ while mounted | ✅ while unlocked | ❌ |
| Hides file names | ✅ | ✅ | ✅ | ❌ |
| Recovery words if you forget the password | ✅ 12 words | ❌ | ✅ recovery key | ❌ |
| Default password hashing | Argon2id, 1 GB | PBKDF2-SHA512 | scrypt | PBKDF2-SHA1 |
| Post-quantum public-key crypto | ✅ ML-KEM-768 + ML-DSA-65 | — no public keys | — | — |
| Independent security audit | ❌ not yet | ✅ | ✅ | — |

VeraCrypt and Cryptomator are excellent and audited; PassSecure trades a virtual drive for a plain folder that opens and locks with the window.

## How long would it take to crack?

Time to try **every** combination, with each app's default settings. These are AI estimates based on public benchmarks and each card's memory speed, so real numbers can vary.

**One NVIDIA RTX 5090** (the strongest consumer graphics card, 32 GB)

| Password | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 million most common passwords | 🚫 not accepted | ~33 minutes | ~42 minutes | under 1 second |
| 8 random letters/digits | 🚫 not accepted | ~1,400 years | ~1,700 years | ~7 months |
| PassSecure minimum (12 random letters + 6 digits) | **~60 trillion years** | ~600 billion years | ~760 billion years | ~250 million years |

**A data-center server with 8× NVIDIA H200** (141 GB each)

| Password | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 million most common passwords | 🚫 not accepted | ~4 minutes | ~2 minutes | under 1 second |
| 8 random letters/digits | 🚫 not accepted | ~170 years | ~80 years | ~25 days |
| PassSecure minimum (12 random letters + 6 digits) | **~3 trillion years** | ~76 billion years | ~35 billion years | ~30 million years |

The 12 recovery words (1154¹² ≈ 5.6 × 10³⁶ combinations) are beyond any computer, today or in the future.

🚫 **PassSecure doesn't accept these passwords.** It requires at least 18 characters (12 letters + 6 digits), blocks sequences and repeated blocks, and warns about dates. The other apps accept them. The universe is about 14 billion years old.

## What is post-quantum here (and what isn't)

A large quantum computer would break today's public-key math (RSA, elliptic curves) with Shor's algorithm. Symmetric encryption is different: Grover's algorithm only halves the strength, so AES-256 keeps about 128 bits of security, which is still out of reach.

- **AES-256-GCM** (file contents) and **Argon2id** (password): already considered safe against quantum computers.
- **ML-KEM-768** (NIST FIPS 203): the public key that lets PassSecure lock a folder **without** asking for the password. It is combined with X25519, so it stays secure as long as either one holds.
- **ML-DSA-65** (NIST FIPS 204): signs the folder metadata and the files locked by your device, so tampered or planted files are caught.

Those are the parts that classic apps would have to replace before quantum computers arrive; PassSecure ships with the NIST standards already.

## Limits you should know

- **While a folder is open, its files are decrypted on disk.** On Windows, turn on BitLocker / Device Encryption to cover this. Omarchy encrypts the whole disk (LUKS) by default.
- Auto-lock works only while PassSecure is running (it lives in the tray and starts with the system).
- If the power is cut or the system crashes with the folder open, the files stay open until PassSecure starts again, then they are locked right away.
- Someone with access to the disk cannot read the files, but can delete them. Keep backups.
- The number of files and their approximate sizes remain visible.

## Build from source

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet test tests/PassSecure2.Core.Tests          # all platforms
```
- **Windows:** double-click `build.bat` (tests → vulnerability check → `publish/PassSecure2.exe`).
- **Linux (Omarchy):** `bash linux/build.sh` then `bash linux/install.sh`.

Dependency versions are locked (`packages.lock.json`).

## Support the project

PassSecure is free and open source. If it keeps your files safe, a donation helps keep development going. Thank you! 💛 The same addresses are in the app under **Apoiar** (Support).

| Coin | Network | Address |
|---|---|---|
| **Bitcoin (BTC)** | Bitcoin (Native SegWit) | `bc1qnkpm79xsymwn0w6gyq7hthrhd247r9pcysqs2w` |
| **Ethereum (ETH)** | Ethereum / ERC-20 | `0xaaee7cd8a131bca4372ef14823a9dfe12f2108e3` |

Send each coin only to its own address and network.

## Credits

Made by [ElChefZ](https://github.com/ElChefZ). Icons from [Phosphor Icons](https://phosphoricons.com) (MIT), font [Red Hat Display](https://github.com/RedHatOfficial/RedHatFont) (OFL 1.1), UI on Linux by [Avalonia](https://avaloniaui.net) (MIT). Full list: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## License

Code: [Apache-2.0](LICENSE). Third-party components keep their own licenses (see `licenses/`).
