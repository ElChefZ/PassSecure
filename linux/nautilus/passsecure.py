# PassSecure: itens no menu de botão direito do Nautilus para pastas protegidas.
# Instalado pelo install.sh em ~/.local/share/nautilus-python/extensions/ (precisa do nautilus-python,
# que já vem no Omarchy). Só chama o app com a pasta; não lê nem guarda nada.
import json
import os
import subprocess
import threading

from gi.repository import GObject, Nautilus

APP = "@BIN@"

# Textos do menu no idioma escolhido no app (~/.local/share/PassSecure2/settings.json); padrão: inglês.
LABELS = {
    "en": ("PassSecure: open with password", "PassSecure: lock now"),
    "pt": ("PassSecure: abrir com senha", "PassSecure: trancar agora"),
    "es": ("PassSecure: abrir con contraseña", "PassSecure: bloquear ahora"),
}


def _labels():
    path = os.path.join(os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share"),
                        "PassSecure2", "settings.json")
    try:
        with open(path, encoding="utf-8") as f:
            lang = json.load(f).get("Language", "en")
    except (OSError, ValueError, AttributeError):
        lang = "en"
    return LABELS.get(lang, LABELS["en"])


def _path(file_info):
    location = file_info.get_location()
    return location.get_path() if location else None


def _is_protected(path):
    return bool(path) and os.path.isfile(os.path.join(path, ".passsecure"))


def _run(*args):
    proc = subprocess.Popen([APP, *args], start_new_session=True,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    # Recolhe o processo quando ele terminar; sem isso cada clique deixava um zumbi no Nautilus
    # (e o install.sh achava que o PassSecure ainda estava rodando).
    threading.Thread(target=proc.wait, daemon=True).start()


class PassSecureMenu(GObject.GObject, Nautilus.MenuProvider):
    def _items(self, path, suffix):
        if not _is_protected(path):
            return []
        open_label, lock_label = _labels()
        open_item = Nautilus.MenuItem(name="PassSecure::open_" + suffix, label=open_label)
        open_item.connect("activate", lambda *_: _run("--open", path))
        lock_item = Nautilus.MenuItem(name="PassSecure::lock_" + suffix, label=lock_label)
        lock_item.connect("activate", lambda *_: _run("--lock", path))
        return [open_item, lock_item]

    def get_file_items(self, files):
        if len(files) != 1 or not files[0].is_directory():
            return []
        return self._items(_path(files[0]), "selected")

    def get_background_items(self, current_folder):
        return self._items(_path(current_folder), "here")
