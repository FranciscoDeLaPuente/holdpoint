"""Genera las capturas de las pantallas del README a partir de las maquetas de la UX.

Captura el marco principal de cada maqueta como PNG de 1280x900, en modo claro y en el
orden del recorrido de la demo, con el Chromium sin interfaz que instala Playwright.

Uso, desde la raíz del repositorio:
    python3 .claude/scripts/capturas-ux.py [dir_maquetas] [dir_salida]

Por defecto lee las maquetas de la UX vigente y escribe en docs/imagenes/ux/.
"""
import pathlib
import subprocess
import sys
import tempfile

CHROME = pathlib.Path.home() / ".cache/ms-playwright/chromium-1248/chrome-linux64/chrome"
WIDTH, HEIGHT = 1280, 900
DEFAULT_MOCKUPS = pathlib.Path("_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/mockups")
DEFAULT_OUTPUT = pathlib.Path("docs/imagenes/ux")

# (fichero de salida, maqueta, número de marco empezando en 1), en el orden del recorrido de la demo
SHOTS = [
    ("01-entrar.png", "key-login.html", 1),
    ("02-servidores.png", "key-servers.html", 1),
    ("03-alta-servidor.png", "key-servers.html", 2),
    ("04-servidor.png", "key-server.html", 1),
    ("05-bandeja.png", "key-inbox.html", 1),
    ("06-sesiones.png", "key-sessions.html", 1),
    ("07-sesion.png", "key-session.html", 1),
    ("08-ajustes.png", "key-settings.html", 1),
]

# Oculta todo menos el marco elegido, que pasa a ocupar la ventana entera; su último hijo
# (el área de la aplicación) se estira para que no quede una franja vacía abajo.
CSS = """<style>
body{visibility:hidden}
.pick{visibility:visible;position:fixed;inset:0;margin:0!important;max-width:none!important;
border:0!important;border-radius:0!important;z-index:2147483647;overflow:hidden}
.pick{display:flex;flex-direction:column}
.pick>:last-child{flex:1}
</style>"""


def pick_frame(html: str, n: int, name: str) -> str:
    """Marca el marco n con la clase pick y añade el CSS que lo aísla."""
    parts = html.split('class="frame"')
    if len(parts) <= n:
        sys.exit(f"{name}: no tiene el marco {n}")
    html = 'class="frame"'.join(parts[:n]) + 'class="frame pick"' + 'class="frame"'.join(parts[n:])
    return html.replace("</head>", CSS + "</head>", 1)


def main(mockups: pathlib.Path, output: pathlib.Path) -> None:
    if not CHROME.exists():
        sys.exit(f"No encuentro Chromium en {CHROME}. Instálalo con: npx playwright install chromium")
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        for file_name, mockup, n in SHOTS:
            html = pick_frame((mockups / mockup).read_text(encoding="utf-8"), n, mockup)
            copy = pathlib.Path(tmp) / f"{file_name}.html"
            copy.write_text(html, encoding="utf-8")
            subprocess.run(
                [str(CHROME), "--headless", "--no-sandbox", "--hide-scrollbars", "--disable-gpu",
                 f"--window-size={WIDTH},{HEIGHT}", f"--screenshot={(output / file_name).resolve()}",
                 copy.as_uri()],
                check=True, capture_output=True, timeout=60,
            )
            print(output / file_name)


if __name__ == "__main__":
    args = [pathlib.Path(a) for a in sys.argv[1:3]]
    main(args[0] if args else DEFAULT_MOCKUPS, args[1] if len(args) > 1 else DEFAULT_OUTPUT)
