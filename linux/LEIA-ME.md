# PassSecure no Linux (Omarchy)

Mesmo núcleo de criptografia da versão Windows (`src/PassSecure2.Core`), com telas em Avalonia (`src/PassSecure2.Linux`).
Feito e conferido contra o Omarchy 4.5 (Arch + Hyprland + Nautilus + barra Quickshell).

## Compilar e instalar (no Omarchy)
1. Copie a pasta `PassSecure2` inteira para o Omarchy (pendrive ou partição compartilhada). As pastas `bin/`, `obj/` e `publish/` não precisam ir.
2. Instale o .NET SDK: `sudo pacman -S --needed dotnet-sdk`
   O Omarchy 4.5 vem com o **Folio** como gerenciador de arquivos; o pedido de senha automático e o trancar ao fechar funcionam com ele. O menu do botão direito existe só no Nautilus; para tê-lo, instale também `nautilus nautilus-python` (com `--overwrite /usr/share/dbus-1/services/org.freedesktop.FileManager1.service`, porque os dois disputam esse serviço D-Bus; o Folio continua instalado).
3. Na pasta do projeto: `bash linux/build.sh` (roda os testes e gera `linux/publish/PassSecure`)
4. `bash linux/install.sh` (sem sudo; tudo fica na sua pasta pessoal)
5. Abra pelo menu de aplicativos (PassSecure) ou rode `passsecure`.

Para remover: `bash linux/uninstall.sh` (mantém as pastas protegidas e a identidade do aparelho).

## Como funciona no Omarchy
- **Bandeja**: ícone na barra do Omarchy. Fechar a janela só esconde; para sair, botão direito no ícone > Sair (tranca o que estiver aberto).
- **Pedir senha ao abrir**: quando uma pasta protegida aparece numa janela do Folio ou do Nautilus (duplo clique, `xdg-open`, caminho digitado), abre o pedido de senha. Folio: o app lê a pasta de cada janela em `/proc/PID/cwd`. Nautilus: propriedade `OpenWindowsWithLocations` do D-Bus. Enquanto você não digita a senha, a janela mostra só os arquivos embaralhados.
- **Trancar ao fechar**: quando nenhuma janela do Folio ou do Nautilus mostra mais a pasta, tudo é criptografado de novo, sem senha.
- **Botão direito no Nautilus**: "PassSecure: abrir com senha" e "PassSecure: trancar agora" em pastas protegidas.
- **Arquivos novos** numa pasta trancada são protegidos sozinhos em alguns segundos.
- **Dormir / desligar / reiniciar**: o app segura o sistema (trava de atraso do systemd-logind) e tranca antes. O logind espera no máximo uns 5 segundos; pasta muito grande pode não terminar a tempo e é trancada quando o app voltar.
- **Iniciar com o sistema**: linha marcada em `~/.config/hypr/autostart.lua` (ligada sozinha na primeira execução; dá para desligar no menu da bandeja).
- **Fechar programas ao trancar**: quem estiver com arquivo da pasta aberto (lido em `/proc`) ou tiver sido aberto com um arquivo dela recebe um pedido para fechar e, depois de 4 s, é encerrado. O que não foi salvo se perde. Nunca fecha Folio, Nautilus, Hyprland, a barra nem terminais.
- **Chave do aparelho**: guardada no chaveiro do sistema (GNOME Keyring, via `secret-tool`), no lugar do DPAPI do Windows. Dados do app em `~/.local/share/PassSecure2/`.
- **Janelas flutuantes**: regra em `~/.config/hypr/passsecure.lua`, carregada por uma linha acrescentada ao fim de `~/.config/hypr/hyprland.lua`.

## Omarchy em máquina virtual (VMware)
- Se a janela do PassSecure não abrir (o app fica na bandeja sem janela), o XWayland pode ter caído: nesta combinação (Hyprland 0.57, VMware sem aceleração 3D) qualquer janela X11 o derruba. Correção: crie `~/.config/uwsm/env.d/30-xwayland-no-glamor` com a linha `export XWAYLAND_NO_GLAMOR=1` e saia/entre na sessão.
- Diagnóstico: `PASSSECURE_DEBUG=1 passsecure` mostra no terminal os passos da inicialização.

## Diferenças e limites
- No Omarchy o disco inteiro já é criptografado (LUKS). Os arquivos abertos no disco só ficam expostos com o PC ligado e desbloqueado.
- Se você usar outro gerenciador de arquivos (nem Folio nem Nautilus), o pedido de senha automático não funciona: abra e tranque pelo app ou pela bandeja.
- Folio com a janela dividida (Ctrl+Alt+N): o app só enxerga a pasta do painel ativo. Se a pasta protegida ficar no painel inativo, ela pode ser trancada.
- Pastas protegidas no Windows abrem no Linux com a senha. Uma pasta protegida no Linux com nomes de arquivo que o Windows não aceita (ex.: com `:`) não abre no Windows.
- O app roda pelo XWayland (Avalonia 11).
