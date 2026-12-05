# PassSecure2

App Windows (C# .NET 10 + WPF) que protege uma pasta: criptografa a pasta e todo o conteúdo com uma senha criada pelo usuário.

Senha: **mínimo de 18 caracteres, com pelo menos 12 letras e 6 números**, em qualquer ordem; pode ir até 64 caracteres e ter símbolos e espaços (ex.: uma frase). Senhas óbvias (sequências, repetições) são recusadas. Ao proteger, o app mostra **12 palavras de recuperação** uma única vez. Pastas protegidas antes desta versão continuam com 7 palavras.

## Requisitos
- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (ou Visual Studio 2026 com "Desenvolvimento para desktop com .NET")

## Rodar
```
dotnet run --project src/PassSecure2.App
dotnet test
```
Gerar um .exe único:
```
dotnet publish src/PassSecure2.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Camadas de segurança (QuantumShield)
| Camada | O que faz | Onde |
|---|---|---|
| Aplicação | Autenticação (senha, palavras), autorização (só o dono gerencia), limite de tentativas erradas (espera crescente após 3 erros) | `Protection/FolderProtectionService.cs` |
| ML-DSA-65 | Assina os metadados de cada pasta; adulteração é detectada e registrada | `Pq/MlDsa65.cs`, `Protection/ProtectionMetadata.cs` |
| ML-KEM-768 + X25519 | Troca de chaves híbrida (para compartilhamento, já pronta no núcleo e testada, mas fora da tela por enquanto) | `Pq/HybridKem.cs` |
| AES-256-GCM | Conteúdo dos arquivos e embrulho das chaves | `Crypto/AesGcmCryptoEngine.cs`, `Security/KeyWrap.cs` |
| Gestão de chaves | Chaves do aparelho guardadas com DPAPI do Windows (invisível); trocar senha sem recriptografar; trocar chave da pasta (rotação, retomável se interrompida); log de auditoria encadeado e assinado | `Identity/`, `Audit/AuditLog.cs` |

Algoritmos pós-quânticos via [BouncyCastle](https://www.bouncycastle.org/) (`BouncyCastle.Cryptography` 2.7.0), que funciona em Windows 10 e 11 sem depender do sistema.

A identidade do aparelho e o log ficam em `%LOCALAPPDATA%\PassSecure2\`. São criados sozinhos no primeiro uso.

## Estrutura
```
src/PassSecure2.Core/
  Rules/RecoveryPhraseGenerator.cs  regra das palavras (definida pelo usuário)
  Rules/WordList.cs                 decifra a lista só em memória
  Resources/words.bin               lista de 1154 palavras CRIPTOGRAFADA (AES-256-GCM)
  Security/PasswordPolicy.cs        mínimo de 12 letras + 6 números, recusa senhas óbvias
  Security/KeyDerivation.cs         Argon2id (1 GB, 4 passadas)
  Security/KeyWrap.cs               embrulha a chave dos arquivos com AES-256-GCM
  Pq/                               ML-DSA-65 e troca híbrida X25519 + ML-KEM-768
  Identity/                         identidade do aparelho, cartão de contato, armazenamento com DPAPI
  Audit/AuditLog.cs                 log de auditoria assinado
  Crypto/AesGcmCryptoEngine.cs      cifra cada arquivo com AES-256-GCM em blocos de 1 MB
  Protection/FolderProtectionService.cs  proteger/desproteger recursivo
  Protection/ProtectionMetadata.cs  arquivo oculto .passsecure na raiz da pasta
src/PassSecure2.App/                interface WPF
tests/PassSecure2.Core.Tests/       testes xUnit
tools/encrypt_wordlist.py           gera o words.bin a partir da lista em texto
wordlist-source/                    lista em texto puro (NÃO distribua; fora do git)
```

## A regra das palavras
Para cada uma das 12 primeiras letras da senha (12 palavras), com os 6 primeiros números dela:

```
valor   = (quantas vezes a letra aparece em toda a lista) × (os 6 números) + aleatório(1..tamanho_da_lista)
palavra = lista[valor mod tamanho_da_lista]
```

O `valor` nunca é exposto (nem em tela, log, arquivo ou mensagem de erro) e o número aleatório não é guardado.

## Como a pasta é protegida
1. O app gera uma **chave aleatória de 256 bits** para os arquivos.
2. Essa chave é guardada no `.passsecure` criptografada duas vezes: uma com `Argon2id(senha)` e outra com `Argon2id(palavras)`. Assim qualquer uma das duas abre a pasta, e nenhuma delas fica salva.
3. Cada arquivo vira `<nome aleatório>.pss` na raiz da pasta (AES-256-GCM, que detecta alteração ou senha errada). O nome verdadeiro, a subpasta, a data e os atributos vão **dentro** do conteúdo criptografado (`Protection/NameEnvelope.cs`), então ninguém vê os nomes nem a estrutura. Subpastas que ficam vazias são apagadas e voltam ao desproteger.
4. A cópia criptografada é gravada no disco primeiro; só depois o original é **sobrescrito com dados aleatórios** e apagado.

Desproteger faz o inverso e apaga o `.passsecure`.

**Arquivos colocados depois de proteger NÃO são criptografados sozinhos.** O app avisa quantos estão sem proteção e o botão **Proteger arquivos novos** criptografa só eles (pede a senha ou as palavras; as duas continuam as mesmas). Se um arquivo novo tiver o mesmo nome de um já protegido, ao desproteger ele volta como `nome (2).ext`.

Pastas protegidas com a versão anterior (`arquivo.ext.pss`, nomes visíveis) continuam abrindo. Para esconder os nomes delas: desproteger e proteger de novo.

## Abrir com senha, trancar ao fechar, proteção automática
O app fica na **bandeja** do Windows (ícone de escudo; fechar a janela só esconde) e vigia as pastas protegidas (`App/TrayController.cs`):

- **Abrir a pasta no Explorador** → a janela sai da pasta e aparece o pedido de senha (ou palavras). Senha certa: todos os arquivos são descriptografados e a pasta é mostrada.
- **Fechar a janela da pasta** (ou sair dela) → todos os arquivos são criptografados de novo, sem pedir senha.
- **Arquivo novo numa pasta trancada** → é protegido sozinho em alguns segundos.
- Menu da bandeja: trancar tudo agora, iniciar com o Windows, sair (sair tranca o que estiver aberto).

Trancar sem senha funciona com uma **chave pública da pasta** (X25519 + ML-KEM-768) gravada nos metadados: qualquer um pode trancar, só a senha/palavras destrancam (a parte privada fica embrulhada com a chave da pasta). Arquivos trancados assim começam com `PSK1`; os criptografados direto com a chave da pasta, com `PSS1`. O app só usa a chave pública se os metadados foram assinados por este aparelho, para ninguém trocá-la no disco. Nenhuma senha ou chave fica na memória enquanto a pasta está aberta.

**Desligamento e travamento com a pasta aberta:**
- Desligar, reiniciar ou sair da conta: o app segura o Windows ("Trancando as pastas protegidas...") e tranca tudo antes.
- Suspender/hibernar: tranca na hora, antes de o PC dormir.
- Queda de energia, tela azul ou o app ser encerrado à força: não há como rodar nada nesse instante; os arquivos ficam abertos no disco até o app iniciar de novo, quando são trancados imediatamente. Por isso o app liga sozinho o "Iniciar com o Windows" na primeira execução (dá para desligar no menu da bandeja).

**Arquivo em uso ao trancar:** o app descobre quais programas estão segurando arquivos da pasta (Restart Manager do Windows, `App/FileLockers.cs`), pede para fecharem e, após 4 segundos, encerra à força os que continuarem abertos (no desligamento/suspensão, na hora). **O que não foi salvo nesses programas se perde.** Nunca fecha o Explorador, serviços ou processos do sistema. Dá para desligar no menu da bandeja ("Ao trancar, fechar programas que estiverem usando os arquivos"); aí o arquivo em uso só é trancado quando o programa fechar.

Limites: só funciona com o app rodando (sem ele, a pasta mostra apenas os arquivos embaralhados e nada novo é protegido); enquanto a pasta está aberta os arquivos ficam descriptografados no disco. "Remover proteção" é o antigo "Desproteger" (tira a proteção de vez).

## Linux (Omarchy)
Versão Linux em `src/PassSecure2.Linux` (Avalonia), mesmo núcleo. Compilar, instalar e detalhes em `linux/LEIA-ME.md`.

## Gerar o .exe no Windows
Dê dois cliques em `build.bat`: ele roda os testes e, só se passarem, atualiza `publish\PassSecure2.exe`. O resultado fica em `build-log.txt`. Precisa do .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

## Proteção da lista de palavras
A lista vai dentro do app criptografada e só é decifrada em memória. Para trocá-la: edite `wordlist-source/words.txt` e rode `python tools/encrypt_wordlist.py wordlist-source/words.txt src/PassSecure2.Core/Resources/words.bin` (requer `pip install cryptography`). Guarde a pasta `wordlist-source/` fora de onde o app for distribuído.

Isto é uma camada extra: como a chave da lista também está no app, alguém decidido consegue extraí-la descompilando o .exe. Um ofuscador de .NET (ex.: ConfuserEx, Obfuscar) dificulta mais. Mesmo com a lista conhecida, as pastas continuam seguras: quem abre é a senha ou as palavras, nunca a lista.

## Limitações
- A pasta continua abrindo no Explorer sem pedir senha: o que protege é a criptografia do conteúdo. Quem abre a pasta vê apenas arquivos de nome aleatório; a quantidade e o tamanho aproximado continuam visíveis.
- Quem tem acesso ao disco (outro usuário, pendrive bootável) não lê os arquivos, mas pode apagá-los ou estragá-los, e pode testar senhas sem o limite de tentativas. Use senha sem palavra de dicionário nem data.
- Sobrescrever o original antes de apagar é o melhor esforço possível: em SSD (e com cópias de sombra, backups ou OneDrive) o sistema pode guardar versões antigas fora do alcance do app. Para cobrir isso, ligue o BitLocker / "Criptografia do dispositivo" do Windows.
- Sem a senha e sem as palavras, os arquivos não podem ser recuperados.
- Força: o sorteio cobre a lista inteira, então as 12 palavras valem cerca de 122 bits (1154 opções por palavra). A senha mínima (12 letras + 6 números, aleatória) tem cerca de 10^23 combinações só com minúsculas. Cada tentativa custa 1 GB de memória no Argon2id; pastas antigas passam para 1 GB ao trocar a senha ou a chave.
