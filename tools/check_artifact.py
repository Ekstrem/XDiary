#!/usr/bin/env python3
# КОПИЯ из LoopMaker/check_artifact.py (источник правды там; правка — в обоих местах).
"""Гейт: проверка артефактов в карточках.

PDR-053 (2026-12-07): Закрыта требует артефакт в ##Результат (ссылка на CI/тест/документ);
Планирование требует ##План с шагами/критериями/артефактами.

    python tools/check_artifact.py                  # гейт (rc=1 при нарушениях)
    python tools/check_artifact.py --selftest       # самопроверка
    python tools/check_artifact.py --report         # только отчёт
"""

import argparse, json, os, re, sys

CONFIG = "loop.config.json"
TASK_ID = re.compile(r"^(?:[A-Z]{2,3})-\d{2,4}\.md$")

STATUS_RE = re.compile(r"Статус:\*\*\s*(.+)")
SECTION_RE = re.compile(r"^##\s+(.+)$", re.M)

# Минимальные требования к ##План (должен содержать хотя бы один из маркеров)
PLAN_MARKERS = [
    r"шаг\b", r"step\b",
    r"критери[йя]\b", r"criteri[ao]n?\b",
    r"зависимост[ьи]\b", r"dependenc",
    r"артефакт\b", r"artifact\b",
    r"тест\b", r"test\b",
    r"прогон\b", r"CI\b", r"run\b",
    r"деплой\b", r"deploy\b",
    r"документ\b", r"document\b",
]

# Минимальные требования к ##Результат (должна быть ссылка или конкретный артефакт)
RESULT_MARKERS = [
    r"https?://",
    r"PR\s*#\d+",
    r"CI\b", r"run\s*\d+",
    r"тест[ыов]\b", r"test\b",
    r"квитанци[яи]\b", r"receipt\b",
    r"принят\b", r"approved\b",
    r"отклонё[нн]\b", r"rejected\b",
    r"закрыт\b", r"closed\b",
    r"\.md\b", r"\.cs\b", r"\.py\b",
]


def field_value(text, name):
    m = re.search(r"\*\*" + re.escape(name) + r":\*\*\s*(.+)", text)
    if m: return m.group(1).strip()
    m = re.search(r"^##\s+" + re.escape(name) + r"\s*$(.*?)(?=^##\s|\Z)", text, re.M | re.S)
    if m: return m.group(1).strip()
    return ""


def status_value(text):
    m = STATUS_RE.search(text)
    return m.group(1).strip().split("(")[0].strip() if m else ""


def task_files(root, cfg):
    backlog = cfg.get("backlog") or "5-backlog"
    folders = [f.get("folder") for f in (cfg.get("task_folders") or []) if f.get("folder")]
    if not folders and os.path.isdir(os.path.join(root, backlog)):
        base = os.path.join(root, backlog)
        folders = [d for d in sorted(os.listdir(base)) if os.path.isdir(os.path.join(base, d))]
    out = []
    for folder in folders:
        base = os.path.join(root, backlog, folder)
        if not os.path.isdir(base): continue
        for fn in sorted(os.listdir(base)):
            if TASK_ID.match(fn):
                out.append(os.path.join(base, fn))
    return out


def check_plan(text):
    """##План должен содержать шаги/критерии/артефакты, не просто 'будет сделано'."""
    plan = field_value(text, "План")
    if not plan.strip():
        return "##План пустой — нужны шаги, критерии, артефакты"
    if len(plan.strip()) < 40:
        return "##План слишком короткий (%d символов) — нужны шаги/критерии/артефакты" % len(plan.strip())
    for marker in PLAN_MARKERS:
        if re.search(marker, plan, re.I):
            return None
    return "##План без шагов/критериев/артефактов — только текст без структуры"


def check_result(text):
    """##Результат должен содержать артефакт (ссылку, тест, квитанцию)."""
    result = field_value(text, "Результат")
    if not result.strip():
        return "##Результат пустой — нужен артефакт (ссылка на CI/тест/документ)"
    for marker in RESULT_MARKERS:
        if re.search(marker, result, re.I):
            return None
    return "##Результат без артефакта — нет ссылки/теста/квитанции"


def scan(root, cfg, grandfathered_until="2026-12-07"):
    problems = []
    for path in task_files(root, cfg):
        rel = os.path.relpath(path, root).replace("\\", "/")
        text = open(path, encoding="utf-8-sig").read()
        status = status_value(text)
        if status == "Планирование":
            err = check_plan(text)
            if err:
                problems.append((rel, status, err))
        elif status == "Закрыта":
            err = check_result(text)
            if err:
                problems.append((rel, status, err))
    return problems


def selftest():
    ok, total = 0, 0
    def t(cond, label):
        nonlocal ok, total; total += 1
        if cond: ok += 1
        else: print("[FAIL] %s" % label)
    t("пустой план" in (check_plan("## План\n\n") or ""),
      "пустой план ловится")
    t(check_plan("## План\n\nподумаю и сделаю") is not None,
      "план без шагов ловится")
    t(check_plan("## План\n\nШаг 1: написать код. Шаг 2: прогнать тесты. Критерии: CI зелёный.") is None,
      "хороший план ок")
    t("без ссылки" in (check_result("## Результат\n\nсделано и работает") or ""),
      "результат без ссылки ловится")
    t(check_result("## Результат\n\nPR #1234 влит, CI 47349626464 PASS") is None,
      "хороший результат ок")
    t(check_result("## Результат\n\nhttps://github.com/Ekstrem/XDiary/actions/runs/12345 — зелёный") is None,
      "результат с URL ок")
    print("check_artifact selftest: %d/%d" % (ok, total))
    return 0 if ok == total else 1


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    ap = argparse.ArgumentParser(description="Гейт: проверка артефактов в карточках")
    ap.add_argument("--root", default=None)
    ap.add_argument("--config", default=None)
    ap.add_argument("--report", action="store_true")
    ap.add_argument("--selftest", action="store_true")
    ap.add_argument("--grandfathered-until", default="2026-12-07")
    args = ap.parse_args()

    if args.selftest:
        sys.exit(selftest())

    root = os.path.abspath(args.root) if args.root else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    cfg_path = args.config or os.path.join(root, CONFIG)
    cfg = json.load(open(cfg_path, encoding="utf-8-sig")) if os.path.exists(cfg_path) else {}

    problems = scan(root, cfg, args.grandfathered_until)

    if not problems:
        print("check_artifact: артефакты в порядке")
        return 0

    print("check_artifact: нарушений %d" % len(problems))
    for rel, status, err in problems[:30]:
        print("  %s [%s]: %s" % (rel, status, err))
    if len(problems) > 30:
        print("  ... ещё %d" % (len(problems) - 30))

    if args.report:
        return 0
    return 1


if __name__ == "__main__":
    sys.exit(main())