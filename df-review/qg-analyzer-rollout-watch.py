#!/usr/bin/env python
"""Почасовой контроль публикации QG-анализаторов и rollout в XDiary.

Запуск без аргументов: 12 контролов с интервалом час; строки пишутся в outbox @DR.
Проверка состояния без записи: python qg-analyzer-rollout-watch.py --once --no-write.
"""
import argparse
import json
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from datetime import datetime
from pathlib import Path

XDIARY = Path(r"C:\Users\About\Documents\GitHub\XDiary")
PYTHON = Path(r"C:\Users\About\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe")
OUTBOX = XDIARY / "5-tech-backlog" / "chat" / "dr.md"
TARGETS = {
    "DigiTFactory.Libraries.SeedWorks": "0.10.2",
    "DigiTFactory.Libraries.CommandRepository.Postgres": "0.4.1",
    "DigiTFactory.Libraries.Analyzers.Domain": "0.8.2",
    "DigiTFactory.Libraries.Analyzers.DomainServices": "0.6.5",
    "DigiTFactory.Libraries.Analyzers.Application": "0.2.1",
    "DigiTFactory.Libraries.Analyzers.Storage": "0.2.1",
    "DigiTFactory.Libraries.Analyzers.CrossCutting": "0.5.0",
    "DigiTFactory.Libraries.Analyzers.Resilience": "0.1.2",
    "DigiTFactory.Libraries.Analyzers.Testing": "0.3.4",
}
MINIMUM_TOTAL = {
    "DigiTFactory.Libraries.SeedWorks": 60,
    "DigiTFactory.Libraries.CommandRepository.Postgres": 25,
    "DigiTFactory.Libraries.Analyzers.Domain": 11,
    "DigiTFactory.Libraries.Analyzers.DomainServices": 10,
    "DigiTFactory.Libraries.Analyzers.Application": 11,
    "DigiTFactory.Libraries.Analyzers.Storage": 10,
    "DigiTFactory.Libraries.Analyzers.CrossCutting": 11,
    "DigiTFactory.Libraries.Analyzers.Resilience": 11,
    "DigiTFactory.Libraries.Analyzers.Testing": 33,
}
JOURNAL_EXPECTED = 9


def run(*args, cwd=None, timeout=60):
    return subprocess.run(
        list(args), cwd=cwd, capture_output=True, text=True,
        encoding="utf-8", errors="replace", timeout=timeout, check=False)


def published_count():
    found = 0
    for package, version in TARGETS.items():
        url = f"https://api.nuget.org/v3-flatcontainer/{package.lower()}/index.json"
        result = run("curl.exe", "-sS", "--max-time", "30", url, timeout=40)
        if result.returncode != 0:
            continue
        try:
            if version in json.loads(result.stdout).get("versions", []):
                found += 1
        except (ValueError, TypeError):
            pass
    return found


def rollout_counts():
    run("git", "-C", str(XDIARY), "fetch", "origin", "--quiet", timeout=90)
    listing = run("git", "-C", str(XDIARY), "ls-tree", "-r", "--name-only",
                  "origin/main", "--", "6-msa", timeout=90)
    files = [line for line in listing.stdout.splitlines() if line.endswith(".csproj")]
    total = {package: 0 for package in TARGETS}
    current = {package: 0 for package in TARGETS}
    journal_total = 0
    journal_current = 0
    for path in files:
        content = run("git", "-C", str(XDIARY), "show", f"origin/main:{path}", timeout=30)
        if content.returncode != 0:
            continue
        try:
            root = ET.fromstring(content.stdout.lstrip("\ufeff"))
        except ET.ParseError:
            continue
        for reference in root.findall(".//PackageReference"):
            package = reference.attrib.get("Include")
            if package not in TARGETS:
                continue
            total[package] += 1
            matches = reference.attrib.get("Version") == TARGETS[package]
            if matches:
                current[package] += 1
            if path.startswith("6-msa/BC-Journal/"):
                journal_total += 1
                journal_current += int(matches)
    builder = run("git", "-C", str(XDIARY), "grep", "-n", "-F",
                  "AggregateOperation<IJournal>", "origin/main", "--",
                  "6-msa/BC-Journal/src/Journal.Domain", timeout=30)
    builder_usages = len(builder.stdout.splitlines()) if builder.returncode == 0 else 0
    return total, current, journal_total, journal_current, builder_usages


def stamp():
    result = run(str(PYTHON), "tools/chat_lint.py", "--next-stamp", cwd=XDIARY)
    return result.stdout.strip() if result.returncode == 0 else datetime.now().strftime("%Y-%m-%d %H:%M")


def append_outbox(text):
    line = f"- [{stamp()}] → @BE + @TL + @EX: {text}\n"
    with OUTBOX.open("a", encoding="utf-8", newline="") as stream:
        stream.write(line)
    print(line, end="")


def control(write=True):
    published = published_count()
    total, current, journal_total, journal_current, builder_usages = rollout_counts()
    total_refs = sum(total.values())
    current_refs = sum(current.values())
    complete = (
        published == len(TARGETS)
        and journal_current == journal_total
        and journal_total >= JOURNAL_EXPECTED
        and builder_usages > 0
        and all(current[p] == total[p] and total[p] >= MINIMUM_TOTAL[p] for p in TARGETS)
    )
    if published < len(TARGETS):
        action = "дождаться индексации всех версий nuget.org"
    elif journal_current != journal_total or builder_usages == 0:
        action = "@BE: builder-пилот Journal требует SeedWorks 0.10.0 и AggregateOperation; @TL: назначить/снять блокер"
    elif not complete:
        action = "@BE: пилот применён, продолжить раскатку остальных BC"
    else:
        action = "ссылки раскатаны; @DR выполняет финальную сверку CI и сборок"
    details = ", ".join(
        f"{p.rsplit('.', 1)[-1]} {current[p]}/{total[p]}" for p in TARGETS)
    text = (
        f"почасовой контроль QG rollout: nuget {published}/{len(TARGETS)}; "
        f"Journal {journal_current}/{journal_total or JOURNAL_EXPECTED}, AggregateOperation={builder_usages}; "
        f"все BC {current_refs}/{total_refs} ({details}); {action}; "
        f"{'контроль завершён' if complete else 'следующий контроль через час'}"
    )
    if write:
        append_outbox(text)
    else:
        print(text)
    return complete, current_refs


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--once", action="store_true")
    parser.add_argument("--no-write", action="store_true")
    args = parser.parse_args()
    if args.once:
        control(write=not args.no_write)
        return
    previous = None
    stalled = 0
    for _ in range(12):
        time.sleep(3600)
        try:
            complete, current_refs = control(write=True)
            stalled = stalled + 1 if current_refs == previous else 0
            previous = current_refs
            if stalled >= 2 and not complete:
                append_outbox("два почасовых контроля без изменения PackageReference; @TL: нужен разбор блокера, раскатка не должна стоять")
                stalled = 0
            if complete:
                return
        except Exception as exc:  # watchdog обязан оставить содержательный след, а не умереть молча
            append_outbox(f"ошибка почасового контроля QG rollout: {type(exc).__name__}: {exc}; следующий контроль через час")
    append_outbox("12 почасовых контролов прошло без полного rollout; watchdog остановлен, @TL: нужна ручная эскалация")


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    main()
