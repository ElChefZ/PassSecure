<div align="center">

<img src="assets/logo.svg" alt="PassSecure" width="420">

### Bloquea una carpeta con contraseña. Se abre cuando la necesitas y se bloquea sola cuando la cierras.

![Precio: gratis](https://img.shields.io/badge/precio-gratis-brightgreen) ![Estado: beta](https://img.shields.io/badge/estado-beta-orange) ![Licencia: Apache-2.0](https://img.shields.io/badge/licencia-Apache--2.0-blue) ![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-16243f) ![Linux: Omarchy](https://img.shields.io/badge/Linux-Omarchy%204.5-16243f) ![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)

[English](README.md) · [Português (BR)](README.pt-BR.md) · **🌐 Español**


<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Descargar%20para%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Descargar para Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Descargar%20para%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Descargar para Linux Omarchy x64" height="40"></a>

</div>

> [!WARNING]
> **Software en beta. Haz una copia de seguridad de tus archivos antes de proteger una carpeta.**
> PassSecure pasó su propio conjunto de pruebas y una revisión de seguridad interna, pero **todavía no** tuvo una auditoría independiente. Si pierdes la contraseña y las 12 palabras de recuperación, **nadie puede recuperar tus archivos**, ni siquiera el autor. Se entrega "tal cual", sin garantía (consulta la [LICENSE](LICENSE)).

**100% gratuito y de código abierto.** Sin anuncios, sin cuenta, sin suscripción, sin versión de pago. Funciona totalmente sin conexión y no envía nada a ningún sitio.

<p align="center">
<img src="assets/screenshots/01-main-window.png" alt="Ventana principal de PassSecure" width="32%">
<img src="assets/screenshots/demo.gif" alt="Medidor de fuerza de PassSecure pasando de Weak a Very strong al escribir" width="32%">
<img src="assets/screenshots/02-strength-meter.png" alt="Creando la contraseña con el medidor de fuerza" width="32%">
</p>

## Qué hace

Elige una carpeta y crea una contraseña. PassSecure cifra todos los archivos que contiene y oculta los nombres. A partir de ahí:

- **Abrir la carpeta** en el Explorador de archivos (Windows) o en Folio / Nautilus (Linux) pide la contraseña y descifra todo.
- **Cerrar la ventana de la carpeta** vuelve a cifrar todo. Bloquear no pide contraseña.
- **Los archivos nuevos** que entren en una carpeta bloqueada se cifran solos en segundos.
- **Apagar, suspender o reiniciar** con la carpeta abierta la bloquea antes.
- **Los programas que usan un archivo** (un documento abierto, por ejemplo) reciben una petición para cerrarse, para que el archivo pueda bloquearse. Lo que no se guardó en ellos se pierde; esta opción se puede desactivar.
- **12 palabras de recuperación** abren la carpeta si olvidas la contraseña. Se muestran una sola vez.
- **English, Português y Español**: elige el idioma en la app (inglés por defecto).

Quien copie la carpeta, o arranque tu PC desde un USB, solo ve archivos con nombres aleatorios y contenido ilegible.

## Descarga

<p align="center">
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Descargar%20para%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Descargar para Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Descargar%20para%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Descargar para Linux Omarchy x64" height="40"></a>
</p>

<sub>Gratis · Windows: instalador de 70 MB (acceso en el menú Inicio + desinstalador; .exe portátil también disponible) · Linux: 41 MB · versiones anteriores en la página de [Releases](../../releases)</sub>

| Sistema | Archivo | Notas |
|---|---|---|
| Windows 10 / 11 (x64) | `PassSecure-Setup-0.9.2-beta-win-x64.exe` | **Recomendado.** Instalador: no pide administrador, acceso en el menú Inicio y (opcional) en el escritorio, opción de iniciar con Windows, se desinstala en Configuración → Aplicaciones. La desinstalación nunca toca tus carpetas protegidas. |
| Windows 10 / 11 (x64), portátil | `PassSecure-win-x64.exe` | Un solo archivo, sin instalación. El .exe **todavía no tiene firma digital**, así que SmartScreen puede avisar: *Más información → Ejecutar de todas formas*. |
| Linux, Omarchy 4.5 (x64) | `PassSecure-linux-x64.tar.gz` | Extrae y ejecuta `bash linux/install.sh`. Funciona con Folio (el gestor de archivos por defecto de Omarchy) y con Nautilus; el menú del botón derecho necesita Nautilus + nautilus-python. Consulta [linux/LEIA-ME.md](linux/LEIA-ME.md). |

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

## Comparación con otras apps

| | **PassSecure** | VeraCrypt | Cryptomator | ZIP con contraseña |
|---|---|---|---|---|
| Gratuito y de código abierto | ✅ | ✅ | ✅ (escritorio) | ✅ |
| Funciona en una carpeta normal, sin unidad virtual | ✅ | ❌ volumen que montar | ❌ bóveda que desbloquear | ⚠️ archivo que extraer |
| Se bloquea sola al cerrar la ventana de la carpeta | ✅ | ❌ | ❌ | ❌ |
| Protege solos los archivos que entren después | ✅ | ✅ mientras está montado | ✅ mientras está desbloqueado | ❌ |
| Oculta los nombres de los archivos | ✅ | ✅ | ✅ | ❌ |
| Palabras de recuperación si olvidas la contraseña | ✅ 12 palabras | ❌ | ✅ clave de recuperación | ❌ |
| Protección de la contraseña por defecto | Argon2id, 1 GB | PBKDF2-SHA512 | scrypt | PBKDF2-SHA1 |
| Criptografía poscuántica de clave pública | ✅ ML-KEM-768 + ML-DSA-65 | — sin clave pública | — | — |
| Auditoría de seguridad independiente | ❌ todavía no | ✅ | ✅ | — |

VeraCrypt y Cryptomator son excelentes y están auditados; PassSecure cambia la unidad virtual por una carpeta normal que se abre y se bloquea con la ventana.

## ¿Cuánto tardarían en romperlo?

Tiempo para probar **todas** las combinaciones, con la configuración por defecto de cada app. Son estimaciones hechas por IA a partir de benchmarks públicos y de la velocidad de memoria de cada tarjeta, así que los números reales pueden variar.

**Una NVIDIA RTX 5090** (la tarjeta gráfica de consumo más potente, 32 GB)

| Contraseña | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 millones de contraseñas más comunes | 🚫 no la acepta | ~33 minutos | ~42 minutos | menos de 1 segundo |
| 8 letras/números aleatorios | 🚫 no la acepta | ~1.400 años | ~1.700 años | ~7 meses |
| Mínimo de PassSecure (12 letras + 6 números aleatorios) | **~60 billones de años** | ~600.000 millones de años | ~760.000 millones de años | ~250 millones de años |

**Un servidor de centro de datos con 8× NVIDIA H200** (141 GB cada una)

| Contraseña | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 millones de contraseñas más comunes | 🚫 no la acepta | ~4 minutos | ~2 minutos | menos de 1 segundo |
| 8 letras/números aleatorios | 🚫 no la acepta | ~170 años | ~80 años | ~25 días |
| Mínimo de PassSecure (12 letras + 6 números aleatorios) | **~3 billones de años** | ~76.000 millones de años | ~35.000 millones de años | ~30 millones de años |

Las 12 palabras de recuperación (1154¹² ≈ 5,6 × 10³⁶ combinaciones) están fuera del alcance de cualquier ordenador, hoy o en el futuro.

🚫 **PassSecure no acepta estas contraseñas.** Exige al menos 18 caracteres (12 letras + 6 números), bloquea secuencias y bloques repetidos y avisa sobre fechas. Las otras apps sí las aceptan. El universo tiene unos 14.000 millones de años.

## Qué es poscuántico aquí (y qué no)

Un ordenador cuántico grande rompería la matemática de clave pública actual (RSA, curvas elípticas) con el algoritmo de Shor. El cifrado simétrico es distinto: el algoritmo de Grover solo reduce la fuerza a la mitad, así que AES-256 conserva unos 128 bits de seguridad, todavía fuera de alcance.

- **AES-256-GCM** (contenido de los archivos) y **Argon2id** (contraseña): ya se consideran seguros frente a ordenadores cuánticos.
- **ML-KEM-768** (NIST FIPS 203): la clave pública que permite bloquear la carpeta **sin** pedir la contraseña. Se combina con X25519, así que sigue siendo segura mientras cualquiera de las dos resista.
- **ML-DSA-65** (NIST FIPS 204): firma los metadatos de la carpeta y los archivos bloqueados por tu equipo, para detectar archivos alterados o introducidos.

Esas son las partes que las apps clásicas tendrán que cambiar antes de que lleguen los ordenadores cuánticos; PassSecure ya incluye los estándares del NIST.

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
