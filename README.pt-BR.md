<div align="center">

<img src="assets/logo.svg" alt="PassSecure" width="420">

### Tranque uma pasta com senha. Ela abre quando você precisa e se tranca sozinha quando você fecha.

![Preço: grátis](https://img.shields.io/badge/pre%C3%A7o-gr%C3%A1tis-brightgreen) ![Status: beta](https://img.shields.io/badge/status-beta-orange) ![Licença: Apache-2.0](https://img.shields.io/badge/licen%C3%A7a-Apache--2.0-blue) ![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-16243f) ![Linux: Omarchy](https://img.shields.io/badge/Linux-Omarchy%204.5-16243f) ![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)

[English](README.md) · **🌐 Português (BR)** · [Español](README.es.md)


<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Baixar%20para%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Baixar para Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Baixar%20para%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Baixar para Linux Omarchy x64" height="40"></a>

</div>

> [!WARNING]
> **Versão beta. Faça backup dos seus arquivos antes de proteger uma pasta.**
> O PassSecure passou na própria bateria de testes e numa revisão de segurança interna, mas **ainda não** teve auditoria independente. Se você perder a senha e as 12 palavras de recuperação, **ninguém consegue recuperar os arquivos**, nem o autor. É fornecido "no estado em que se encontra", sem garantia (veja a [LICENSE](LICENSE)).

**100% gratuito e de código aberto.** Sem anúncios, sem conta, sem assinatura, sem versão paga. Funciona totalmente offline e não envia nada para lugar nenhum.

<p align="center">
<img src="assets/screenshots/01-main-window.png" alt="Tela principal do PassSecure" width="32%">
<img src="assets/screenshots/demo.gif" alt="Medidor de força do PassSecure indo de Weak a Very strong enquanto a senha é digitada" width="32%">
<img src="assets/screenshots/02-strength-meter.png" alt="Criando a senha com o medidor de força" width="32%">
</p>

## O que ele faz

Escolha uma pasta e crie uma senha. O PassSecure criptografa todos os arquivos dela e esconde os nomes. Depois disso:

- **Abrir a pasta** no Explorador de Arquivos (Windows) ou no Folio / Nautilus (Linux) pede a senha e descriptografa tudo.
- **Fechar a janela da pasta** criptografa tudo de novo. Trancar não pede senha.
- **Arquivos novos** colocados numa pasta trancada são criptografados sozinhos em segundos.
- **Desligar, suspender ou reiniciar** com a pasta aberta tranca antes.
- **Programas usando um arquivo** (um documento aberto, por exemplo) recebem um pedido para fechar, para o arquivo poder ser trancado. O que não foi salvo neles se perde; dá para desligar essa opção.
- **12 palavras de recuperação** abrem a pasta se você esquecer a senha. Elas aparecem uma única vez.
- **English, Português e Español**: escolha o idioma no app (inglês por padrão).

Quem copiar a pasta, ou ligar o seu PC por um pendrive, vê só arquivos de nome aleatório e conteúdo embaralhado.

## Download

<p align="center">
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-Setup-0.9.2-beta-win-x64.exe"><img src="https://img.shields.io/badge/Baixar%20para%20Windows-PassSecure%200.9.2%20beta-2ea44f?style=for-the-badge" alt="⬇ Baixar para Windows PassSecure 0.9.2 beta" height="40"></a>
<a href="https://github.com/ElChefZ/PassSecure/releases/download/v0.9.2-beta/PassSecure-linux-x64.tar.gz"><img src="https://img.shields.io/badge/Baixar%20para%20Linux-Omarchy%20x64-16243f?style=for-the-badge&logo=linux&logoColor=white" alt="⬇ Baixar para Linux Omarchy x64" height="40"></a>
</p>

<sub>Grátis · Windows: instalador de 70 MB (atalho no Menu Iniciar + desinstalador; .exe portátil também disponível) · Linux: 41 MB · versões anteriores na página [Releases](../../releases)</sub>

| Sistema | Arquivo | Observações |
|---|---|---|
| Windows 10 / 11 (x64) | `PassSecure-Setup-0.9.2-beta-win-x64.exe` | **Recomendado.** Instalador: não pede administrador, atalho no Menu Iniciar e (opcional) na área de trabalho, opção de iniciar com o Windows, desinstala em Configurações → Aplicativos. A desinstalação nunca mexe nas suas pastas protegidas. |
| Windows 10 / 11 (x64), portátil | `PassSecure-win-x64.exe` | Arquivo único, sem instalação. O .exe **ainda não tem assinatura digital**, então o SmartScreen pode avisar: *Mais informações → Executar assim mesmo*. |
| Linux, Omarchy 4.5 (x64) | `PassSecure-linux-x64.tar.gz` | Extraia e rode `bash linux/install.sh`. Funciona com o Folio (gerenciador padrão do Omarchy) e com o Nautilus; o menu do botão direito precisa do Nautilus + nautilus-python. Veja [linux/LEIA-ME.md](linux/LEIA-ME.md). |

Confira o download com o `SHA256SUMS.txt` da release.

## Regras da senha

- No mínimo **18 caracteres**, com **pelo menos 12 letras e 6 números**, em qualquer ordem. Até 64 caracteres; símbolos e espaços são permitidos.
- Senhas óbvias (sequências como `12345`, fileiras do teclado, caracteres repetidos) são recusadas.
- Um medidor de força avisa sobre escolhas previsíveis, como números que parecem uma data.

## Como os arquivos são protegidos

| Camada | O que faz |
|---|---|
| **AES-256-GCM** | Criptografa cada arquivo com uma subchave própria; qualquer alteração ou chave errada é detectada |
| **Argon2id, 1 GB** | Transforma a senha (ou as 12 palavras) em chave. Cada tentativa custa 1 GB de memória, o que deixa a quebra por placa de vídeo lenta |
| **Nomes escondidos** | O nome verdadeiro, a subpasta, a data e os atributos ficam *dentro* do arquivo criptografado; no disco ele é só `a3f9….pss` |
| **X25519 + ML-KEM-768** | Chave pública híbrida pós-quântica: permite trancar a pasta sem a senha |
| **ML-DSA-65** | Assinatura pós-quântica nos metadados da pasta e nos arquivos trancados por este aparelho; arquivos adulterados ou plantados vão para quarentena |
| **Chave do aparelho** | Guardada pelo DPAPI do Windows ou pelo chaveiro do GNOME no Linux |

Uma chave aleatória de 256 bits criptografa os arquivos. Essa chave é guardada duas vezes, embrulhada pela senha e pelas palavras de recuperação, então qualquer uma das duas abre a pasta e nenhuma fica salva em lugar nenhum.

A criptografia vem do [BouncyCastle](https://www.bouncycastle.org/csharp/) (ML-KEM, ML-DSA, X25519), do [Konscious Argon2](https://github.com/kmaragon/Konscious.Security.Cryptography) e do AES-GCM do .NET. Nenhum algoritmo foi feito em casa.

Detalhes técnicos: [docs/TECNICO.pt-BR.md](docs/TECNICO.pt-BR.md) · Política de segurança: [SECURITY.md](SECURITY.md)

## Comparação com outros apps

| | **PassSecure** | VeraCrypt | Cryptomator | ZIP com senha |
|---|---|---|---|---|
| Gratuito e de código aberto | ✅ | ✅ | ✅ (desktop) | ✅ |
| Funciona numa pasta comum, sem drive virtual | ✅ | ❌ volume para montar | ❌ cofre/drive para desbloquear | ⚠️ arquivo para extrair |
| Tranca sozinho quando você fecha a janela da pasta | ✅ | ❌ | ❌ | ❌ |
| Protege sozinho os arquivos colocados depois | ✅ | ✅ enquanto montado | ✅ enquanto desbloqueado | ❌ |
| Esconde os nomes dos arquivos | ✅ | ✅ | ✅ | ❌ |
| Palavras de recuperação se esquecer a senha | ✅ 12 palavras | ❌ | ✅ chave de recuperação | ❌ |
| Proteção padrão da senha | Argon2id, 1 GB | PBKDF2-SHA512 | scrypt | PBKDF2-SHA1 |
| Criptografia pós-quântica de chave pública | ✅ ML-KEM-768 + ML-DSA-65 | — sem chave pública | — | — |
| Auditoria de segurança independente | ❌ ainda não | ✅ | ✅ | — |

VeraCrypt e Cryptomator são excelentes e auditados; o PassSecure troca o drive virtual por uma pasta comum que abre e tranca junto com a janela.

## Quanto tempo levaria para quebrar?

Tempo para testar **todas** as combinações, com as configurações padrão de cada app. São estimativas feitas por IA a partir de benchmarks públicos e da velocidade de memória de cada placa, então os números reais podem variar.

**Uma NVIDIA RTX 5090** (a placa de vídeo comum mais forte, 32 GB)

| Senha | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 milhões de senhas mais comuns | 🚫 não aceita | ~33 minutos | ~42 minutos | menos de 1 segundo |
| 8 letras/números aleatórios | 🚫 não aceita | ~1.400 anos | ~1.700 anos | ~7 meses |
| Mínimo do PassSecure (12 letras + 6 números aleatórios) | **~60 trilhões de anos** | ~600 bilhões de anos | ~760 bilhões de anos | ~250 milhões de anos |

**Um servidor de data center com 8× NVIDIA H200** (141 GB cada)

| Senha | **PassSecure** | VeraCrypt | Cryptomator | ZIP (AES) |
|---|---|---|---|---|
| 10 milhões de senhas mais comuns | 🚫 não aceita | ~4 minutos | ~2 minutos | menos de 1 segundo |
| 8 letras/números aleatórios | 🚫 não aceita | ~170 anos | ~80 anos | ~25 dias |
| Mínimo do PassSecure (12 letras + 6 números aleatórios) | **~3 trilhões de anos** | ~76 bilhões de anos | ~35 bilhões de anos | ~30 milhões de anos |

As 12 palavras de recuperação (1154¹² ≈ 5,6 × 10³⁶ combinações) estão além de qualquer computador, hoje ou no futuro.

🚫 **O PassSecure não aceita essas senhas.** Ele exige no mínimo 18 caracteres (12 letras + 6 números), bloqueia sequências e blocos repetidos e avisa sobre datas. Os outros apps aceitam. O universo tem cerca de 14 bilhões de anos.

## O que é pós-quântico aqui (e o que não é)

Um computador quântico grande quebraria a matemática de chave pública usada hoje (RSA, curvas elípticas) com o algoritmo de Shor. A criptografia simétrica é diferente: o algoritmo de Grover só corta a força pela metade, então o AES-256 continua com cerca de 128 bits de segurança, ainda fora de alcance.

- **AES-256-GCM** (conteúdo dos arquivos) e **Argon2id** (senha): já considerados seguros contra computadores quânticos.
- **ML-KEM-768** (NIST FIPS 203): a chave pública que permite trancar a pasta **sem** pedir a senha. É combinada com X25519, então continua segura enquanto qualquer uma das duas resistir.
- **ML-DSA-65** (NIST FIPS 204): assina os metadados da pasta e os arquivos trancados pelo seu aparelho, para detectar arquivos adulterados ou plantados.

Essas são as partes que os apps clássicos vão ter de trocar antes de os computadores quânticos chegarem; o PassSecure já vem com os padrões do NIST.

## Limites que você deve conhecer

- **Enquanto a pasta está aberta, os arquivos ficam descriptografados no disco.** No Windows, ligue o BitLocker / Criptografia do dispositivo para cobrir isso. O Omarchy já criptografa o disco inteiro (LUKS).
- O trancamento automático só funciona com o PassSecure rodando (ele fica na bandeja e inicia com o sistema).
- Se a energia cair ou o sistema travar com a pasta aberta, os arquivos ficam abertos até o PassSecure iniciar de novo, e aí são trancados na hora.
- Quem tem acesso ao disco não lê os arquivos, mas pode apagá-los. Mantenha backups.
- A quantidade de arquivos e o tamanho aproximado de cada um continuam visíveis.

## Compilar a partir do código

Requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet test tests/PassSecure2.Core.Tests          # qualquer sistema
```
- **Windows:** dois cliques no `build.bat` (testes → checagem de vulnerabilidades → `publish/PassSecure2.exe`).
- **Linux (Omarchy):** `bash linux/build.sh` e depois `bash linux/install.sh`.

As versões das dependências são travadas (`packages.lock.json`).

## Apoie o projeto

O PassSecure é gratuito e de código aberto. Se ele protege os seus arquivos, uma doação ajuda a manter o desenvolvimento. Obrigado! 💛 Os mesmos endereços estão no app, no botão **Apoiar**.

| Moeda | Rede | Endereço |
|---|---|---|
| **Bitcoin (BTC)** | Bitcoin (Native SegWit) | `bc1qnkpm79xsymwn0w6gyq7hthrhd247r9pcysqs2w` |
| **Ethereum (ETH)** | Ethereum / ERC-20 | `0xaaee7cd8a131bca4372ef14823a9dfe12f2108e3` |

Envie cada moeda só para o endereço e a rede dela.

## Créditos

Feito por [ElChefZ](https://github.com/ElChefZ). Ícones do [Phosphor Icons](https://phosphoricons.com) (MIT), fonte [Red Hat Display](https://github.com/RedHatOfficial/RedHatFont) (OFL 1.1), interface no Linux com [Avalonia](https://avaloniaui.net) (MIT). Lista completa: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Licença

Código: [Apache-2.0](LICENSE). Componentes de terceiros mantêm as próprias licenças (veja `licenses/`).
