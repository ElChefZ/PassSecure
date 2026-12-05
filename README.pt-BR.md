<div align="center">

<img src="assets/logo.svg" alt="PassSecure" width="420">

### Tranque uma pasta com senha. Ela abre quando você precisa e se tranca sozinha quando você fecha.

![Status: beta](https://img.shields.io/badge/status-beta-orange) ![Licença: Apache-2.0](https://img.shields.io/badge/licen%C3%A7a-Apache--2.0-blue) ![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-16243f) ![Linux: Omarchy](https://img.shields.io/badge/Linux-Omarchy%204.5-16243f) ![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)

[English](README.md) · **🌐 Português (BR)** · [Español](README.es.md)

</div>

> [!WARNING]
> **Versão beta. Faça backup dos seus arquivos antes de proteger uma pasta.**
> O PassSecure passou na própria bateria de testes e numa revisão de segurança interna, mas **ainda não** teve auditoria independente. Se você perder a senha e as 12 palavras de recuperação, **ninguém consegue recuperar os arquivos**, nem o autor. É fornecido "no estado em que se encontra", sem garantia (veja a [LICENSE](LICENSE)).

## O que ele faz

Escolha uma pasta e crie uma senha. O PassSecure criptografa todos os arquivos dela e esconde os nomes. Depois disso:

- **Abrir a pasta** no Explorador de Arquivos (Windows) ou no Nautilus (Linux) pede a senha e descriptografa tudo.
- **Fechar a janela da pasta** criptografa tudo de novo. Trancar não pede senha.
- **Arquivos novos** colocados numa pasta trancada são criptografados sozinhos em segundos.
- **Desligar, suspender ou reiniciar** com a pasta aberta tranca antes.
- **Programas usando um arquivo** (um documento aberto, por exemplo) recebem um pedido para fechar, para o arquivo poder ser trancado. O que não foi salvo neles se perde; dá para desligar essa opção.
- **12 palavras de recuperação** abrem a pasta se você esquecer a senha. Elas aparecem uma única vez.

Quem copiar a pasta, ou ligar o seu PC por um pendrive, vê só arquivos de nome aleatório e conteúdo embaralhado.

## Download

Baixe a versão mais recente na página [Releases](../../releases).

| Sistema | Arquivo | Observações |
|---|---|---|
| Windows 10 / 11 (x64) | `PassSecure-win-x64.exe` | Arquivo único, sem instalação. O .exe **ainda não tem assinatura digital**, então o SmartScreen pode avisar: *Mais informações → Executar assim mesmo*. |
| Linux, Omarchy 4.5 (x64) | `PassSecure-linux-x64.tar.gz` | Extraia e rode `bash linux/install.sh`. Precisa do Nautilus e do nautilus-python. Veja [linux/LEIA-ME.md](linux/LEIA-ME.md). |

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
