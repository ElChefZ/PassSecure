<div align="center">

<img src="assets/logo.svg" alt="PassSecure" width="420">

### Bloquea una carpeta con contraseña. Se abre cuando la necesitas y se bloquea sola cuando la cierras.

![Estado: beta](https://img.shields.io/badge/estado-beta-orange) ![Licencia: Apache-2.0](https://img.shields.io/badge/licencia-Apache--2.0-blue) ![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-16243f) ![Linux: Omarchy](https://img.shields.io/badge/Linux-Omarchy%204.5-16243f) ![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)

[English](README.md) · [Português (BR)](README.pt-BR.md) · **🌐 Español**

</div>

> [!WARNING]
> **Software en beta. Haz una copia de seguridad de tus archivos antes de proteger una carpeta.**
> PassSecure pasó su propio conjunto de pruebas y una revisión de seguridad interna, pero **todavía no** tuvo una auditoría independiente. Si pierdes la contraseña y las 12 palabras de recuperación, **nadie puede recuperar tus archivos**, ni siquiera el autor. Se entrega "tal cual", sin garantía (consulta la [LICENSE](LICENSE)).

## Qué hace

Elige una carpeta y crea una contraseña. PassSecure cifra todos los archivos que contiene y oculta los nombres. A partir de ahí:

- **Abrir la carpeta** en el Explorador de archivos (Windows) o en Nautilus (Linux) pide la contraseña y descifra todo.
- **Cerrar la ventana de la carpeta** vuelve a cifrar todo. Bloquear no pide contraseña.
- **Los archivos nuevos** que entren en una carpeta bloqueada se cifran solos en segundos.
- **Apagar, suspender o reiniciar** con la carpeta abierta la bloquea antes.
- **Los programas que usan un archivo** (un documento abierto, por ejemplo) reciben una petición para cerrarse, para que el archivo pueda bloquearse. Lo que no se guardó en ellos se pierde; esta opción se puede desactivar.
- **12 palabras de recuperación** abren la carpeta si olvidas la contraseña. Se muestran una sola vez.

Quien copie la carpeta, o arranque tu PC desde un USB, solo ve archivos con nombres aleatorios y contenido ilegible.

## Descarga

Descarga la última versión en la página de [Releases](../../releases).

| Sistema | Archivo | Notas |
|---|---|---|
| Windows 10 / 11 (x64) | `PassSecure-win-x64.exe` | Un solo archivo, sin instalación. El .exe **todavía no tiene firma digital**, así que SmartScreen puede avisar: *Más información → Ejecutar de todas formas*. |
| Linux, Omarchy 4.5 (x64) | `PassSecure-linux-x64.tar.gz` | Extrae y ejecuta `bash linux/install.sh`. Necesita Nautilus y nautilus-python. Consulta [linux/LEIA-ME.md](linux/LEIA-ME.md). |

Comprueba la descarga con el `SHA256SUMS.txt` de la release.

## Reglas de la contraseña

- Al menos **18 caracteres**, con **al menos 12 letras y 6 números**, en cualquier orden. Hasta 64 caracteres; se permiten símbolos y espacios.
- Las contraseñas obvias (secuencias como `12345`, filas del teclado, caracteres repetidos) se rechazan.
- Un medidor de fuerza avisa de las elecciones previsibles, como números que parecen una fecha.

## Cómo protege tus archivos

| Capa | Qué hace |
|---|---|
| **AES-256-GCM** | Cifra cada archivo con su propia subclave; cualquier cambio o clave incorrecta se detecta |
| **Argon2id, 1 GB** | Convierte la contraseña (o las 12 palabras) en una clave. Cada intento cuesta 1 GB de memoria, lo que hace lento el ataque con tarjetas gráficas |
| **Nombres ocultos** | El nombre real, la subcarpeta, la fecha y los atributos se guardan *dentro* del archivo cifrado; en el disco es solo `a3f9….pss` |
| **X25519 + ML-KEM-768** | Clave pública híbrida poscuántica: permite bloquear la carpeta sin la contraseña |
| **ML-DSA-65** | Firma poscuántica en los metadatos de la carpeta y en los archivos bloqueados por este equipo; los archivos alterados o introducidos van a cuarentena |
| **Clave del equipo** | La guarda DPAPI de Windows o el llavero de GNOME en Linux |

Una clave aleatoria de 256 bits cifra los archivos. Esa clave se guarda dos veces, envuelta por la contraseña y por las palabras de recuperación, así que cualquiera de las dos abre la carpeta y ninguna se guarda en ningún sitio.

La criptografía viene de [BouncyCastle](https://www.bouncycastle.org/csharp/) (ML-KEM, ML-DSA, X25519), [Konscious Argon2](https://github.com/kmaragon/Konscious.Security.Cryptography) y el AES-GCM de .NET. Ningún algoritmo es casero.

Detalles técnicos (en portugués): [docs/TECNICO.pt-BR.md](docs/TECNICO.pt-BR.md) · Política de seguridad: [SECURITY.md](SECURITY.md)

## Límites que debes conocer

- **Mientras la carpeta está abierta, sus archivos están descifrados en el disco.** En Windows, activa BitLocker / Cifrado del dispositivo para cubrirlo. Omarchy cifra todo el disco (LUKS) por defecto.
- El bloqueo automático solo funciona con PassSecure en ejecución (vive en la bandeja e inicia con el sistema).
- Si se corta la luz o el sistema se cuelga con la carpeta abierta, los archivos quedan abiertos hasta que PassSecure vuelva a iniciar, y entonces se bloquean enseguida.
- Quien tenga acceso al disco no puede leer los archivos, pero sí borrarlos. Mantén copias de seguridad.
- La cantidad de archivos y su tamaño aproximado siguen siendo visibles.

## Compilar desde el código

Requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet test tests/PassSecure2.Core.Tests          # cualquier sistema
```
- **Windows:** doble clic en `build.bat` (pruebas → comprobación de vulnerabilidades → `publish/PassSecure2.exe`).
- **Linux (Omarchy):** `bash linux/build.sh` y después `bash linux/install.sh`.

Las versiones de las dependencias están fijadas (`packages.lock.json`).

## Apoya el proyecto

PassSecure es gratuito y de código abierto. Si protege tus archivos, una donación ayuda a mantener el desarrollo. ¡Gracias! 💛 Las mismas direcciones están en la app, en el botón **Apoiar** (Apoyar).

| Moneda | Red | Dirección |
|---|---|---|
| **Bitcoin (BTC)** | Bitcoin (Native SegWit) | `bc1qnkpm79xsymwn0w6gyq7hthrhd247r9pcysqs2w` |
| **Ethereum (ETH)** | Ethereum / ERC-20 | `0xaaee7cd8a131bca4372ef14823a9dfe12f2108e3` |

Envía cada moneda solo a su propia dirección y red.

## Créditos

Hecho por [ElChefZ](https://github.com/ElChefZ). Iconos de [Phosphor Icons](https://phosphoricons.com) (MIT), fuente [Red Hat Display](https://github.com/RedHatOfficial/RedHatFont) (OFL 1.1), interfaz en Linux con [Avalonia](https://avaloniaui.net) (MIT). Lista completa: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Licencia

Código: [Apache-2.0](LICENSE). Los componentes de terceros conservan sus propias licencias (consulta `licenses/`).
