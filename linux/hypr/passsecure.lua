-- PassSecure: janelas do app (senha, avisos, tela principal) flutuam centralizadas.
-- Instalado pelo install.sh do PassSecure; o uninstall.sh remove.
o.window("^(PassSecure|passsecure)$", { float = true })
o.window("^(PassSecure|passsecure)$", { center = true })
