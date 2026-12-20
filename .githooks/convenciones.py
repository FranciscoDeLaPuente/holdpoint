#!/usr/bin/env python3
"""Convenciones de ramas y commits de Holdpoint.

Un único sitio para las reglas, con tres usos:

  convenciones.py hook-claude        Hook PreToolUse (Bash) de Claude Code. Lee el JSON
                                     por stdin; si el comando crea una rama o hace un
                                     commit con un nombre o mensaje inválido, crea una
                                     rama epic/ o task/ desde una rama base que no toca,
                                     hace un commit o un merge en main, se salta los hooks de git
                                     (--no-verify, -n, core.hooksPath), nombra un fichero
                                     de secretos (.env y variantes salvo .env.example,
                                     *.pem, *.key) o menciona una variable de emergencia,
                                     sale con código 2 y lo explica por stderr.
  convenciones.py commit-msg <fich>  Hook commit-msg de git (lo llama .githooks/commit-msg).
  convenciones.py pre-commit         Hook pre-commit de git: bloquea los commits en main
                                     y los que llevan secretos según gitleaks (AD-24).
  convenciones.py pre-merge-commit   Hook pre-merge-commit de git: bloquea los merges en
                                     main, que solo entran por pull request.
  convenciones.py rama <nombre>      Valida un nombre de rama (pruebas manuales).
  convenciones.py asunto <texto>     Valida el asunto de un commit (pruebas manuales).
"""

import json
import os
import re
import shlex
import subprocess
import sys

TIPOS_RAMA = ("epic", "task", "poc", "feature", "fix", "docs", "chore", "refactor", "test", "ci")
# Flujo por work item: la épica (Issue Feature) parte de main y vuelve a main por pull
# request; la tarea (Issue Task) parte de la rama de su épica y vuelve a ella. Los
# tickets no tienen rama: se hacen en la de su tarea.
RAMA_BASE = {"epic": ("main",), "task": ("epic/",)}
TIPOS_COMMIT = ("feat", "fix", "docs", "chore", "refactor", "test", "ci", "build", "perf")
MAX_ASUNTO = 72
RAMA_PROTEGIDA = "main"
# Salida de emergencia, solo para una persona en su terminal: el hook de Claude Code
# bloquea cualquier comando que la mencione.
VAR_PERMITIR_MAIN = "HOLDPOINT_PERMITIR_MAIN"
# Igual, para saltarse gitleaks ante un falso positivo que no se pueda marcar de otra forma.
VAR_OMITIR_GITLEAKS = "HOLDPOINT_OMITIR_GITLEAKS"
VARS_EMERGENCIA = (VAR_PERMITIR_MAIN, VAR_OMITIR_GITLEAKS)
# Ficheros de secretos que Claude Code no puede tocar por shell (AD-24, capa 1);
# .env.example sí, porque solo tiene valores de prueba.
RE_FICHERO_SECRETO = re.compile(
    r"(?<![\w.-])\.env(?:\.(?!example\b)[\w.-]+)?(?![\w.-])"
    r"|[\w./-]+\.(?:pem|key)\b"
)
# Formas de saltarse los hooks de git (main, gitleaks y commit-msg). Se permite activar
# los del repo (git config core.hooksPath .githooks) y consultar el valor (--get).
RE_SALTA_HOOKS = re.compile(r"--no-verify\b|(?<!--get )core\.hooksPath(?!\s+\.githooks\b)")
AYUDA_SALTA_HOOKS = (
    "El comando se salta los hooks de git (--no-verify, -n o core.hooksPath): son los que "
    "protegen main y pasan gitleaks (AD-24). Solo una persona, en su terminal, puede hacerlo."
)

RE_RAMA = re.compile(
    r"^(main"
    r"|feature/entrega-[0-9]+-fpg"
    r"|final-project-fpg"  # rama de la entrega final de LIDR, sin prefijo feature/
    r"|(" + "|".join(TIPOS_RAMA) + r")/([0-9]+-)?[a-z0-9]+(-[a-z0-9]+)*"
    r")$"
)
RE_ASUNTO = re.compile(
    r"^(" + "|".join(TIPOS_COMMIT) + r")(\([a-z0-9][a-z0-9-]*\))?!?: (?P<desc>\S.*)$"
)
# Mensajes que genera git y no se tocan.
RE_ASUNTO_GIT = re.compile(r"^(Merge |Revert \"|fixup! |squash! |amend! )")

AYUDA_RAMA = (
    "Formato de rama: main, feature/entrega-N-fpg, final-project-fpg o <tipo>/<slug-en-kebab-case>\n"
    f"  tipos: {', '.join(TIPOS_RAMA)}\n"
    "  número de Issue opcional al principio del slug\n"
    "  ejemplos: epic/14-base, task/15-validar-supuestos, docs/arquitectura\n"
    "  epic/ parte de main; task/ parte de la rama epic/ de su épica"
)
AYUDA_COMMIT = (
    "Formato de commit (Conventional Commits en español):\n"
    "  <tipo>(<ámbito opcional>): <descripción>\n"
    f"  tipos: {', '.join(TIPOS_COMMIT)}\n"
    f"  descripción en minúscula, sin punto final; asunto de {MAX_ASUNTO} caracteres como máximo\n"
    "  ejemplo: docs(arnes): añade CLAUDE.md y registro de IA\n"
    "  Refs #n del Issue en el cuerpo, si aplica"
)

AYUDA_GITLEAKS_FALTA = (
    "El hook pre-commit necesita gitleaks para buscar secretos (AD-24) y no está instalado.\n"
    "  Instálalo (Linux x64) desde https://github.com/gitleaks/gitleaks/releases y déjalo en el PATH,\n"
    "  por ejemplo en ~/.local/bin/gitleaks, y vuelve a hacer el commit."
)
AYUDA_GITLEAKS_SECRETO = (
    "gitleaks ha encontrado posibles secretos en lo que vas a commitear (arriba, ocultos).\n"
    "  Sácalos del código: los secretos solo viven en .env, que no se sube (AD-24).\n"
    "  Si es un falso positivo, márcalo con un comentario «gitleaks:allow» en esa línea."
)

AYUDA_MAIN = (
    f"En {RAMA_PROTEGIDA} no se commitea ni se fusiona en local: todo entra por pull request.\n"
    f"  Trabajo de una épica: rama epic/<n>-<slug> desde main, y sus tareas en task/<n>-<slug>\n"
    f"  desde la rama de la épica. Lo demás: <tipo>/<slug> desde main. Luego, pull request a main."
)


def error_rama(nombre):
    """Devuelve el motivo del rechazo, o None si el nombre es válido."""
    if RE_RAMA.match(nombre):
        return None
    return f"Rama «{nombre}» no válida.\n{AYUDA_RAMA}"


def error_asunto(asunto):
    """Devuelve el motivo del rechazo, o None si el asunto es válido."""
    if RE_ASUNTO_GIT.match(asunto):
        return None
    if len(asunto) > MAX_ASUNTO:
        return f"El asunto tiene {len(asunto)} caracteres (máximo {MAX_ASUNTO}).\n{AYUDA_COMMIT}"
    m = RE_ASUNTO.match(asunto)
    if not m:
        return f"Asunto «{asunto}» no válido.\n{AYUDA_COMMIT}"
    desc = m.group("desc")
    if desc[0].isupper():
        return f"La descripción empieza en mayúscula: «{desc}».\n{AYUDA_COMMIT}"
    if desc.endswith("."):
        return f"La descripción termina en punto: «{desc}».\n{AYUDA_COMMIT}"
    return None


def git(args, cwd=None):
    """Salida de un comando git, o None si falla (no es un repo, git no instalado...)."""
    try:
        r = subprocess.run(["git", *args], cwd=cwd, capture_output=True, text=True, timeout=10)
    except (OSError, subprocess.SubprocessError):
        return None
    return r.stdout.strip() if r.returncode == 0 else None


def en_rama_protegida(cwd=None):
    return git(["rev-parse", "--abbrev-ref", "HEAD"], cwd) == RAMA_PROTEGIDA


def rama_actual(cwd=None):
    return git(["rev-parse", "--abbrev-ref", "HEAD"], cwd)


def error_base(nombre, base):
    """Motivo del rechazo si una rama epic/ o task/ no parte de su rama base, o None."""
    tipo = nombre.split("/", 1)[0]
    if tipo not in RAMA_BASE or base is None:
        return None
    base = re.sub(r"^(origin|refs/heads|refs/remotes/origin)/", "", base)
    if any(base == b or (b.endswith("/") and base.startswith(b)) for b in RAMA_BASE[tipo]):
        return None
    esperada = "main" if tipo == "epic" else "la rama epic/ de su épica"
    return (f"La rama «{nombre}» parte de «{base}», pero una rama {tipo}/ parte de {esperada}.\n"
            f"  Sitúate en ella antes de crearla o indícala como punto de partida.")


# --- Análisis de comandos de shell -------------------------------------------------

SEPARADORES = {"&&", "||", ";", "|", "&", "\n", "(", ")", ";;", "|&"}


def segmentos(comando):
    """Parte un comando de shell en comandos simples (listas de tokens)."""
    lex = shlex.shlex(comando, posix=True, punctuation_chars="();<>|&\n")
    lex.whitespace = " \t\r"
    lex.whitespace_split = True
    actual, todos = [], []
    for tok in lex:
        if tok in SEPARADORES or set(tok) <= set("();|&\n"):
            if actual:
                todos.append(actual)
            actual = []
        else:
            actual.append(tok)
    if actual:
        todos.append(actual)
    return todos


def subcomando_git(tokens):
    """Si el comando es git, devuelve (subcomando, argumentos); si no, None."""
    # Saltar asignaciones de entorno (VAR=x git ...)
    i = 0
    while i < len(tokens) and re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", tokens[i]):
        i += 1
    if i >= len(tokens) or tokens[i].rsplit("/", 1)[-1] != "git":
        return None
    i += 1
    while i < len(tokens) and tokens[i].startswith("-"):
        if tokens[i] in ("-C", "-c", "--git-dir", "--work-tree", "--namespace"):
            i += 2
        else:
            i += 1
    if i >= len(tokens):
        return None
    return tokens[i], tokens[i + 1:]


def siguiente_posicional(args, j):
    """Primer argumento no opción después de la posición j (el punto de partida), o None."""
    for a in args[j + 1:]:
        if not a.startswith("-"):
            return a
    return None


def ramas_creadas(sub, args):
    """(nombre, punto de partida o None) de las ramas que crea o renombra el comando git."""
    nombres = []
    if sub == "checkout":
        for j, a in enumerate(args):
            if a in ("-b", "-B", "--orphan") and j + 1 < len(args):
                nombres.append((args[j + 1], siguiente_posicional(args, j + 1)))
    elif sub == "switch":
        for j, a in enumerate(args):
            if a in ("-c", "-C", "--create", "--force-create", "--orphan") and j + 1 < len(args):
                nombres.append((args[j + 1], siguiente_posicional(args, j + 1)))
            elif a.startswith(("--create=", "--force-create=")):
                nombres.append((a.split("=", 1)[1], siguiente_posicional(args, j)))
    elif sub == "worktree" and args and args[0] == "add":
        for j, a in enumerate(args):
            if a in ("-b", "-B") and j + 1 < len(args):
                resto = [x for x in args[j + 2:] if not x.startswith("-")]
                nombres.append((args[j + 1], resto[1] if len(resto) > 1 else None))
    elif sub == "branch":
        solo_consulta = {
            "-d", "-D", "--delete", "-l", "--list", "-a", "--all", "-r", "--remotes",
            "--show-current", "-v", "-vv", "--verbose", "--contains", "--no-contains",
            "--merged", "--no-merged", "--points-at", "-u", "--set-upstream-to",
            "--unset-upstream", "--edit-description", "--format", "--sort",
        }
        if any(a in solo_consulta or a.startswith(("--set-upstream-to=", "--format=", "--sort="))
               for a in args):
            return []
        renombra = any(a in ("-m", "-M", "-c", "-C", "--move", "--copy") for a in args)
        posicionales = [a for a in args if not a.startswith("-")]
        if renombra and posicionales:
            nombres.append((posicionales[-1], None))
        elif posicionales:
            nombres.append((posicionales[0], posicionales[1] if len(posicionales) > 1 else None))
    return nombres


def mensaje_commit(args):
    """Primer mensaje pasado con -m; None si no hay o no se puede leer (heredoc, -F...)."""
    for j, a in enumerate(args):
        if a in ("-m", "--message"):
            return args[j + 1] if j + 1 < len(args) else None
        if a.startswith("--message="):
            return a.split("=", 1)[1]
        if a.startswith("-") and not a.startswith("--") and "m" in a[1:]:
            resto = a[a.index("m", 1) + 1:]
            if resto:
                return resto
            return args[j + 1] if j + 1 < len(args) else None
    return None


def revisar_comando(comando, cwd=None):
    """Lista de errores de convención en un comando de shell."""
    errores = []
    for var in VARS_EMERGENCIA:
        if var in comando:
            return [f"El comando menciona {var}: esa salida de emergencia es solo "
                    f"para una persona en su terminal."]
    m = RE_FICHERO_SECRETO.search(comando)
    if m:
        return [f"El comando nombra «{m.group(0)}», un fichero con secretos: Claude Code no "
                f"los lee ni los modifica (AD-24). Usa .env.example para los valores de prueba."]
    if RE_SALTA_HOOKS.search(comando):
        return [AYUDA_SALTA_HOOKS]
    try:
        partes = segmentos(comando)
    except ValueError:
        # Comillas sin cerrar o heredoc: búsqueda aproximada de ramas;
        # el commit lo valida el hook commit-msg de git.
        for m in re.finditer(r"git\s+(?:checkout\s+-[bB]|switch\s+-[cC])\s+([^\s;&|]+)", comando):
            nombre = m.group(1).strip("'\"")
            e = error_rama(nombre) or error_base(nombre, rama_actual(cwd))
            if e:
                errores.append(e)
        return errores
    rama_incierta = False  # tras un checkout/switch no se sabe en qué rama se hace el commit
    for tokens in partes:
        r = subcomando_git(tokens)
        if not r:
            continue
        sub, args = r
        if sub == "commit" and any(
                a.startswith("-") and not a.startswith("--") and "n" in a[1:].split("m")[0]
                for a in args):
            errores.append(AYUDA_SALTA_HOOKS)  # -n es --no-verify en git commit
        if (sub in ("commit", "merge") and not rama_incierta and en_rama_protegida(cwd)
                and not (sub == "merge" and ("--ff-only" in args or "--abort" in args))):
            errores.append(AYUDA_MAIN)
        for nombre, base in ramas_creadas(sub, args):
            if base is None and not rama_incierta:
                base = rama_actual(cwd)
            e = error_rama(nombre) or error_base(nombre, base)
            if e:
                errores.append(e)
        if sub in ("checkout", "switch", "worktree", "reset", "rebase"):
            rama_incierta = True
        if sub == "commit":
            msg = mensaje_commit(args)
            if msg is None or "$(" in msg or "`" in msg:
                continue
            asunto = msg.strip().splitlines()[0] if msg.strip() else ""
            e = error_asunto(asunto)
            if e:
                errores.append(e)
    return errores


# --- Puntos de entrada --------------------------------------------------------------

def hook_claude():
    try:
        datos = json.load(sys.stdin)
        comando = datos.get("tool_input", {}).get("command", "")
        cwd = datos.get("cwd") or None
    except Exception:
        return 0  # Si no se puede leer la entrada, no se bloquea.
    errores = revisar_comando(comando, cwd)
    if errores:
        print("Bloqueado por las convenciones del repo (ver CLAUDE.md):\n"
              + "\n\n".join(errores), file=sys.stderr)
        return 2
    return 0


def commit_msg(fichero):
    with open(fichero, encoding="utf-8") as f:
        lineas = [l.rstrip("\n") for l in f if not l.startswith("#")]
    asunto = next((l.strip() for l in lineas if l.strip()), "")
    e = error_asunto(asunto)
    if e:
        print(e, file=sys.stderr)
        return 1
    return 0


AYUDA_CONTRATO = "El contrato OpenAPI ha cambiado: revísalo y añádelo"
CONTRATO_OPENAPI = "docs/openapi.yaml"
CODIGO_DEL_CONTRATO = ("src/Holdpoint.Bff/", "src/Holdpoint.Domain/")


def contrato_sin_anadir(cwd=None):
    """True si el commit toca el bff o Domain y docs/openapi.yaml está modificado sin preparar (AD-20)."""
    preparados = git(["diff", "--cached", "--name-only"], cwd) or ""
    if not any(f.startswith(CODIGO_DEL_CONTRATO) for f in preparados.splitlines()):
        return False
    return bool(git(["diff", "--name-only", "--", CONTRATO_OPENAPI], cwd))


def pre_commit():
    if os.environ.get(VAR_PERMITIR_MAIN) != "1" and en_rama_protegida():
        print(AYUDA_MAIN, file=sys.stderr)
        return 1
    if contrato_sin_anadir():
        print(AYUDA_CONTRATO, file=sys.stderr)
        return 1
    if os.environ.get(VAR_OMITIR_GITLEAKS) == "1":
        return 0
    return buscar_secretos()


def pre_merge_commit():
    if os.environ.get(VAR_PERMITIR_MAIN) != "1" and en_rama_protegida():
        print(AYUDA_MAIN, file=sys.stderr)
        return 1
    return 0


def buscar_secretos():
    """Pasa gitleaks por lo preparado para el commit; sin gitleaks, no deja hacerlo."""
    try:
        r = subprocess.run(
            ["gitleaks", "git", "--pre-commit", "--staged", "--redact", "--no-banner", "--verbose"],
            capture_output=True, text=True, timeout=120,
        )
    except FileNotFoundError:
        print(AYUDA_GITLEAKS_FALTA, file=sys.stderr)
        return 1
    if r.returncode != 0:
        print((r.stdout + r.stderr).strip(), file=sys.stderr)
        print(AYUDA_GITLEAKS_SECRETO, file=sys.stderr)
        return 1
    return 0


def main(argv):
    if len(argv) >= 2 and argv[1] == "hook-claude":
        return hook_claude()
    if len(argv) == 2 and argv[1] == "pre-commit":
        return pre_commit()
    if len(argv) == 2 and argv[1] == "pre-merge-commit":
        return pre_merge_commit()
    if len(argv) == 3 and argv[1] == "commit-msg":
        return commit_msg(argv[2])
    if len(argv) == 3 and argv[1] in ("rama", "asunto"):
        e = (error_rama if argv[1] == "rama" else error_asunto)(argv[2])
        print(e or "OK", file=sys.stderr if e else sys.stdout)
        return 1 if e else 0
    print(__doc__, file=sys.stderr)
    return 64


if __name__ == "__main__":
    sys.exit(main(sys.argv))
