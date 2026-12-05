# Third-party notices — PassSecure

PassSecure includes the components below. This file and the `licenses/` folder must accompany every
distributed copy of the program.

| Component | Used for | License | Source |
|---|---|---|---|
| BouncyCastle.Cryptography 2.7.0 | ML-KEM-768, ML-DSA-65, X25519 | Bouncy Castle License (MIT) | https://www.bouncycastle.org/csharp/ |
| Konscious.Security.Cryptography.Argon2 1.3.1 | Argon2id key derivation | MIT | https://github.com/kmaragon/Konscious.Security.Cryptography |
| System.Security.Cryptography.ProtectedData 10.0.0 | DPAPI (Windows device key) | MIT | https://github.com/dotnet/runtime |
| .NET 10 Runtime / Windows Desktop Runtime | runtime (bundled in the executables) | MIT | https://github.com/dotnet |
| Avalonia 11.3.23 (Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent) | Linux user interface | MIT | https://github.com/AvaloniaUI/Avalonia |
| Phosphor Icons (via the Favowrite collection, regular style) | interface icons | MIT | https://phosphoricons.com |
| Red Hat Display | interface and logo font | SIL OFL 1.1 | https://github.com/RedHatOfficial/RedHatFont |

License texts: `licenses/THIRD-PARTY-MIT.txt` (MIT and Bouncy Castle), `licenses/PHOSPHOR-LICENSE`,
`licenses/OFL-RedHatDisplay.txt`. Transitive packages pulled by Avalonia are listed in
`src/PassSecure2.Linux/packages.lock.json` and are MIT-licensed by their authors.

"Red Hat" is a trademark of Red Hat, Inc.; using the font implies no affiliation. The PassSecure logo
(folder with a keyhole and a bowler hat) is an original design.
