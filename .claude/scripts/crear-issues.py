#!/usr/bin/env python3
"""Crea en GitHub las épicas, historias y tickets de una especificación JSON.

Uso: python3 .claude/scripts/crear-issues.py <spec.json> [--dry-run]

La especificación es un JSON con «epics», «stories» y «tickets» (ver main()): cada ticket
lleva story, layer, title, que, ficheros, acs y prueba. Las de la sesión 6 no se guardan:
su contenido ya está en los Issues #2 a #78.

- Épica: tipo Feature. Historia: tipo Task, sub-issue de su épica. Ticket: tipo Ticket,
  sub-issue de su historia, con el campo de issue «Capa».
- El cuerpo de cada historia se extrae de epics.md (enunciado, criterios y cabecera).
- Cada Issue se asigna a Francisco y se añade al Project «Holdpoint» con Status = Todo.
- Es idempotente: guarda lo creado en issues-state.json (junto a este script) y no
  vuelve a crear una clave que ya esté ahí.
"""
import json
import pathlib
import re
import subprocess
import sys
import tempfile
import time

REPO_ROOT = pathlib.Path(__file__).resolve().parents[2]
EPICS_MD = REPO_ROOT / "_bmad-output/planning-artifacts/epics.md"
EPICS_REL = "_bmad-output/planning-artifacts/epics.md"
STATE = pathlib.Path(__file__).with_name("issues-state.json")

REPO_ID = "R_kgDOV5KUTw"
ASSIGNEE_ID = "U_kgDOCfV_wQ"  # FranciscoDeLaPuente
PROJECT_ID = "PVT_kwHOCfV_wc4BtFdu"
STATUS_FIELD = "PVTSSF_lAHOCfV_wc4BtFduzhrQkX4"
STATUS_TODO = "f75ad846"
TYPES = {"Feature": "IT_kwDOCfV_wc4caGzr", "Task": "IT_kwDOCfV_wc4caGzp", "Ticket": "IT_kwDOCfV_wc449Ulm"}
MILESTONES = {"Entrega 2": "MI_kwDOV5KUT84BLxey", "Entrega final": "MI_kwDOV5KUT84BLxez"}
CAPA_FIELD = "IFSS_kgDOAwTmbw"
CAPA = {"Backend": "IFSSO_kgDOBUlmiw", "Frontend": "IFSSO_kgDOBUlmjQ", "BD": "IFSSO_kgDOBUlmjg"}

CREATE = """mutation($input: CreateIssueInput!) {
  createIssue(input: $input) { issue { id number url } }
}"""
ADD_ITEM = """mutation($p: ID!, $c: ID!) {
  addProjectV2ItemById(input: {projectId: $p, contentId: $c}) { item { id } }
}"""
SET_STATUS = """mutation($p: ID!, $i: ID!, $f: ID!, $o: String!) {
  updateProjectV2ItemFieldValue(input: {projectId: $p, itemId: $i, fieldId: $f, value: {singleSelectOptionId: $o}}) { projectV2Item { id } }
}"""


def gql(query, variables):
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as f:
        json.dump({"query": query, "variables": variables}, f)
        path = f.name
    out = subprocess.run(["gh", "api", "graphql", "--input", path], capture_output=True, text=True)
    pathlib.Path(path).unlink()
    data = json.loads(out.stdout or "{}")
    if out.returncode != 0 or data.get("errors"):
        raise SystemExit(f"Error de GraphQL: {out.stdout}{out.stderr}")
    return data["data"]


def story_section(key):
    text = EPICS_MD.read_text()
    m = re.search(rf"^### Story {re.escape(key)}: (.+?)$\n(.*?)(?=^### Story |^## )", text, re.S | re.M)
    if not m:
        raise SystemExit(f"No encuentro la historia {key} en epics.md")
    return m.group(1).strip(), m.group(2).strip()


def acs_of(key):
    _, body = story_section(key)
    return {m.group(1): m.group(0) for m in re.finditer(r"^- \*\*(AC-\d+)\.\*\*.*$", body, re.M)}


def story_body(key, epic_number):
    title, body = story_section(key)
    header = re.search(r"^\*\*Milestone:\*\*.*$", body, re.M).group(0)
    user_story = re.search(r"^As a .*?So that .*?$", body, re.S | re.M).group(0)
    notes = body[re.search(r"^\*\*Milestone:\*\*.*$", body, re.M).end():re.search(r"^As a ", body, re.M).start()].strip()
    acs = body[body.index("**Acceptance Criteria:**") + len("**Acceptance Criteria:**"):].strip()
    parts = [
        "## Historia", "", user_story, "",
        "## Criterios de aceptación", "",
        "Cada criterio es una prueba, escrita antes del código por un subagente aislado (TDD, convención «Pruebas» de la arquitectura).", "",
        acs, "",
        "## Qué cubre", "", header, "",
    ]
    if notes:
        parts += [notes, ""]
    parts += [f"Épica: #{epic_number} · Fuente: `{EPICS_REL}`, historia {key}. Los tickets de cada capa son los sub-issues de esta historia."]
    return "\n".join(parts)


def ticket_body(t, story_number):
    acs = acs_of(t["story"])
    lines = ["## Qué hacer", ""] + [f"- {x}" for x in t["que"]] + ["", "## Ficheros y carpetas", "", "Según el Structural Seed de la arquitectura:", ""]
    lines += [f"- {x}" for x in t["ficheros"]] + ["", "## Criterios de aceptación", ""]
    lines += [f"De la historia #{story_number} que cubre este ticket:", ""]
    for ac in t["acs"]:
        ac_id = ac.split(" ")[0]
        if ac_id not in acs:
            raise SystemExit(f"{t['key']}: la historia {t['story']} no tiene {ac_id}")
        line = acs[ac_id]
        if " " in ac:
            line += f" *(en este ticket: {ac.split(' ', 1)[1]})*"
        lines.append(line)
    lines += ["", "## Cómo se prueba", "", t["prueba"], "", f"Historia: #{story_number} · Capa: {t['layer']}"]
    return "\n".join(lines)


ITEMS = """query($id: ID!) {
  node(id: $id) { ... on Issue { projectItems(first: 10) { nodes { id project { id }
    fieldValueByName(name: "Status") { ... on ProjectV2ItemFieldSingleSelectValue { name } } } } } }
}"""


def ensure_todo(issue_id):
    """El Project añade solo los Issues nuevos (auto-añadido); si no lo ha hecho, se añade aquí."""
    item = None
    for _ in range(5):
        nodes = gql(ITEMS, {"id": issue_id})["node"]["projectItems"]["nodes"]
        item = next((n for n in nodes if n["project"]["id"] == PROJECT_ID), None)
        if item:
            break
        time.sleep(2)
    if not item:
        item = gql(ADD_ITEM, {"p": PROJECT_ID, "c": issue_id})["addProjectV2ItemById"]["item"]
        item["fieldValueByName"] = None
    if (item.get("fieldValueByName") or {}).get("name") != "Todo":
        gql(SET_STATUS, {"p": PROJECT_ID, "i": item["id"], "f": STATUS_FIELD, "o": STATUS_TODO})


def create(state, key, title, body, type_name, milestone, parent=None, layer=None, dry=False):
    if key in state:
        print(f"= {key} ya existe: #{state[key]['number']}")
        return state[key]
    inp = {"repositoryId": REPO_ID, "title": title, "body": body, "issueTypeId": TYPES[type_name], "milestoneId": MILESTONES[milestone],
           "assigneeIds": [ASSIGNEE_ID]}
    if parent:
        inp["parentIssueId"] = parent["id"]
    if layer:
        inp["issueFields"] = [{"fieldId": CAPA_FIELD, "singleSelectOptionId": CAPA[layer]}]
    if dry:
        print(f"[dry] {type_name} {title} ({milestone}{', ' + layer if layer else ''})")
        return {"id": "DRY", "number": 0, "url": ""}
    issue = gql(CREATE, {"input": inp})["createIssue"]["issue"]
    ensure_todo(issue["id"])
    state[key] = {"id": issue["id"], "number": issue["number"], "url": issue["url"]}
    STATE.write_text(json.dumps(state, indent=2, ensure_ascii=False))
    print(f"+ {key}: #{issue['number']} {issue['url']}")
    return state[key]


def main():
    spec = json.loads(pathlib.Path(sys.argv[1]).read_text())
    dry = "--dry-run" in sys.argv
    state = json.loads(STATE.read_text()) if STATE.exists() else {}
    for epic in spec["epics"]:
        e = create(state, f"E{epic['key']}", epic["title"], epic["body"], "Feature", epic["milestone"], dry=dry)
        for story in [s for s in spec["stories"] if s["epic"] == epic["key"]]:
            title, _ = story_section(story["key"])
            s = create(state, f"S{story['key']}", f"{story['key']} {title}", story_body(story["key"], e["number"]),
                       "Task", story["milestone"], parent=e, dry=dry)
            for t in [t for t in spec["tickets"] if t["story"] == story["key"]]:
                create(state, f"T{t['story']}-{t['layer']}", f"{t['story']} [{t['layer']}] {t['title']}",
                       ticket_body(t, s["number"]), "Ticket", story["milestone"], parent=s, layer=t["layer"], dry=dry)


if __name__ == "__main__":
    main()
