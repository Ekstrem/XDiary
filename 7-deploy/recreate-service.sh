#!/usr/bin/env bash
# recreate-service.sh — пересоздать ОДИН сервис из строки запуска в deploy.sh (DO-052).
#
# Зачем: `deploy.sh` пересоздаёт ВСЕ контейнеры. Для частичного деплоя нужно уметь
# пересоздавать только изменённые — иначе front-only коммит перезапускает бэкенд.
#
# Использование:
#   ./recreate-service.sh <service>              # как в deploy.sh (тег single)
#   ./recreate-service.sh <service> --image <id> # откат на конкретный digest/ID
#   ./recreate-service.sh --list                 # какие сервисы знает deploy.sh
#
# Гарантии:
#   * сначала собираем и валидируем команду (bash -n), только потом удаляем контейнер;
#   * 3 попытки; при провале — печатаем готовую команду восстановления и выходим с 1.
set -uo pipefail

# 2026-11-07: на VPS `/home/deploy/deploy.sh` — ШИМ (DO-066: только `exec` в актуальный
# скрипт), а не сам скрипт. Из-за этого `recreate-service` искал строку запуска в шиме,
# получал ПУСТОЕ тело (1 байт) и падал «контейнер не поднялся» — так `deploy-dev` не ехал
# 5 раундов. Берём реальный скрипт: сначала рядом с этим файлом, потом /opt, потом шим.
if [ -z "${DEPLOY_SH:-}" ]; then
  for cand in "$(dirname "$0")/deploy.sh" /opt/xdiary/7-deploy/deploy.sh /home/deploy/deploy.sh; do
    if [ -f "$cand" ] && ! head -3 "$cand" | grep -q 'exec bash /opt/xdiary/7-deploy'; then
      DEPLOY_SH="$cand"
      break
    fi
  done
  DEPLOY_SH="${DEPLOY_SH:-/home/deploy/deploy.sh}"
fi
# @TL/@AR 2026-11-07: тег берём из images.lock посервисно. Раньше здесь было жёстко
# `TAG=single`, из-за этого `update.sh` (который пинит образы по lock) пересоздавал
# контейнеры на старом `:single` — и dev оставался старше прода.
LOCK_FILE="${LOCK_FILE:-$(dirname "$0")/images.lock}"
tag_of() {
  [ -f "$LOCK_FILE" ] || { echo ""; return; }
  awk -v s="$1" '!/^#/ && NF>=2 && $1==s {print $2; exit}' "$LOCK_FILE"
}
dig_of() {
  [ -f "$LOCK_FILE" ] || { echo ""; return; }
  awk -v s="$1" '!/^#/ && NF>=2 && $1==s {for (i=3;i<=NF;i++) if ($i ~ /^digest=/) {sub(/^digest=/,"",$i); print $i; exit}}' "$LOCK_FILE"
}
DEPLOY_DIR="${DEPLOY_DIR:-/opt/xdiary/7-deploy}"
# DO-111: строка запуска из deploy.sh содержит ${DB_PASSWORD}; значение берём из secrets/.env,
# иначе при пересоздании одного сервиса переменная окажется пустой и сервис упадёт с 28P01.
if [ -f "$DEPLOY_DIR/secrets/.env" ]; then
  set -a; . "$DEPLOY_DIR/secrets/.env"; set +a
fi
SVCS_ALL="journal partners catalog somatic-series daily-metrics garmin-gateway apple-health-gateway analytics privacy portability client api-gateway"

say() { printf '%s\n' "$*"; }
die() { printf 'recreate-service: ОШИБКА: %s\n' "$*" >&2; exit 1; }

# DO-128 (@TL 2026-11-18 00:10): выровнять rootless/sudo. Если sudo есть, но без пароля
# не работает — сообщаем заранее, а не в середине rm -f.
if command -v sudo >/dev/null 2>&1 && ! sudo -n true 2>/dev/null; then
  echo "recreate-service: ПРЕДУПРЕЖДЕНИЕ: sudo доступен, но sudo -n true не проходит — root-пространство не чистим" >&2
fi

# DO-152 (P1, инцидент 2026-11-20 00:37): run и проверка обязаны быть в ОДНОМ store.
# deploy.sh в репо — rootful (`sudo -n podman run`), а прод-стек — rootless ⇒ recreate
# извлекал строку из deploy.sh и создавал контейнер в root-store, которого шлюз (rootless)
# не видит (прод отвечал 500 на журнале, хотя контейнер был Up в root-store).
# Режим выбираем той же логикой, что update.sh:50-57 (источник правды там), а префикс
# `sudo -n` в извлечённой строке подменяем выбранным.
PODMAN_SUDO=""
if [ "$(id -u)" -ne 0 ]; then
  # DO-153 (инцидент 2026-11-20): `podman ps` от deploy может УПАСТЬ под нагрузкой (сокет
  # rootless-system-service занят, пока создаются 12 контейнеров) — тогда grep не находит
  # `xdiary-pg`, и ветка «иначе rootful» тихо создаёт контейнер в НЕПРАВИЛЬНОМ store
  # (apple-health-gateway и analytics ушли в root-store, прогон failure).
  # Ошибка `podman ps` ≠ «контейнера нет»: различаем по rc. Ошибка — отказ, а не rootful вслепую.
  __ps_out="$(podman ps -a --format '{{.Names}}' 2>&1)"
  __ps_rc=$?
  if [ "$__ps_rc" != "0" ]; then
    die "не могу определить podman-режим: podman ps вернул rc=$__ps_rc (${__ps_out:0:120}) — не выбираю store вслепую"
  fi
  # BE 01:31 (02.12): «ЛЮБОЙ xdiary-* в rootless = rootless-среда» самоподдерживается:
  # один промах (recreate 22:16 на rootful-dev создал api-gateway в rootless-store) —
  # и все следующие детекты навсегда rootless. ЯКОРЬ — стековая БД `xdiary-pg`
  # (деплоится один раз, рядом со стеком, бродячих копий не создаёт). `ps -a` (не ps):
  # Exited в момент рестарта БД не вводит в заблуждение (@TE 08:58). Неоднозначность
  # (якорь в ОБОИХ store) — громкий отказ, не выбор вслепую (DO-153).
  __pg_rl=$(printf '%s\n' "$__ps_out" | grep -cx 'xdiary-pg')
  __pg_rf=$(sudo -n podman ps -a --format '{{.Names}}' 2>/dev/null | grep -cx 'xdiary-pg')
  if [ "$__pg_rl" -ge 1 ] && [ "$__pg_rf" -ge 1 ]; then
    die "якорь xdiary-pg есть в ОБОИХ store (rootless=$__pg_rl, rootful=$__pg_rf) — стек расщеплён, не выбираю вслепую; сними бродячую копию"
  fi
  if [ "$__pg_rl" -ge 1 ]; then
    PODMAN_SUDO=""          # стек живёт в rootless — sudo не нужен
  elif [ "$__pg_rf" -ge 1 ]; then
    PODMAN_SUDO="sudo -n"   # стек в root-store — среда root
  else
    die "якорь xdiary-pg не найден ни в rootless, ни в rootful — стек отсутствует; recreate бессмысленен"
  fi
  say "podman-режим: ${PODMAN_SUDO:-rootless (без sudo)}"
fi

[ -f "$DEPLOY_SH" ] || die "нет $DEPLOY_SH"

if [ "${1:-}" = "--list" ]; then
  for s in $SVCS_ALL; do
    # DO-145 (@AR 15:43): в deploy.sh все строки имеют `--replace` (и `sudo -n`), поэтому
    # жёсткий литерал `podman run -d --name` не матчился НИ РАЗУ. Ищем по маркеру `--name`.
    grep -Eq "podman run .*--name xdiary-$s([[:space:]]|$)" "$DEPLOY_SH" && echo "$s"
  done
  exit 0
fi

# DO-145 (@AR 2026-11-19 15:47): САМОТЕСТ на реальном deploy.sh. Класс дефекта, на котором
# потеряли три прогона: литерал поиска разошёлся с форматом строки (`--replace`, `sudo -n`).
# `bash -n` такое не ловит — синтаксис валиден. Проверяем ФАКТ для каждого сервиса:
#   1) строка запуска извлекается (BODY непустой);
#   2) в ней ровно одна команда `podman run`;
#   3) последний аргумент — образ `ghcr.io/ekstrem/xdiary-<svc>:<tag из lock>`.
if [ "${1:-}" = "--selftest" ]; then
  __bad=0
  __n=0
  for s in $SVCS_ALL; do
    __n=$((__n + 1))
    __tmp="$(mktemp "/tmp/selftest-$s.XXXXXX")"
    python3 - "$DEPLOY_SH" "$s" "$__tmp" <<'PY' || true
import re
import sys
dep, svc, out = sys.argv[1:4]
src = open(dep, encoding='utf-8').read().replace('\\\n', ' ')
rx = re.compile(r'podman run\b[^\n]*--name xdiary-%s\b' % re.escape(svc))
line = next((l for l in src.splitlines() if rx.search(l)), '')
line = line.strip()
line = re.sub(r'(\s*(?:2?>\s*/dev/null|&>\s*/dev/null|2>&1))+\s*$', '', line)
open(out, 'w', encoding='utf-8').write(line + '\n')
PY
    __tag="$(tag_of "$s" 2>/dev/null || true)"
    __size="$(wc -c < "$__tmp" 2>/dev/null | tr -d ' ')"
    __cnt="$(grep -cE '^[[:space:]]*(sudo -n )?podman run' "$__tmp" 2>/dev/null || true)"
    __img="$(tail -1 "$__tmp" 2>/dev/null | awk '{print $NF}')"
    # В deploy.sh образ записан как `ghcr.io/.../<svc>:$TAG` — переменная подставляется в runner
    # строкой `TAG=<lock_tag>` выше. Поэтому принимаем либо `:$TAG`, либо уже подставленный тег:
    # проверяем, что образ указывает на ЭТОТ сервис и его тег — `$TAG` либо `$lock_tag`.
    __want_var="ghcr.io/ekstrem/xdiary-$s:\$TAG"
    __want_lit="ghcr.io/ekstrem/xdiary-$s:$__tag"
    if [ "${__size:-0}" -gt 1 ] && [ "${__cnt:-0}" = "1" ] && [ -n "$__tag" ] \
       && { [ "$__img" = "$__want_var" ] || [ "$__img" = "$__want_lit" ]; }; then
      printf '  [OK ] %-22s tag=%s img=%s\n' "$s" "${__tag:-ПУСТО}" "${__img##*:}"
    else
      printf '  [FAIL] %-22s size=%s cnt=%s img=%s tag=%s\n' "$s" "${__size:-0}" "${__cnt:-0}" "${__img:-нет}" "${__tag:-ПУСТО}"
      __bad=$((__bad + 1))
    fi
    rm -f "$__tmp"
  done
  if [ "$__bad" = "0" ]; then
    say "selftest: OK — $__n сервисов: команда извлекается, ровно одна, образ = <svc>:<tag из lock>"
    exit 0
  fi
  echo "selftest: FAIL — $__bad из $__n сервисов не проходят проверку формата (это дефект поиска, не данных)" >&2
  exit 5
fi

SVC="${1:-}"

# ---------- ожидаемый набор add-host ----------
gen_expected() {
  # ожидаемый список хостов для сервиса $1 (без самого себя)
  local svc="${1:-$SVC}" gen="" raw=""
  for cand in /opt/xdiary/tools/gen-hosts.py "$(dirname "$DEPLOY_SH")/gen-hosts.py"; do
    [ -f "$cand" ] && { gen="$cand"; break; }
  done
  [ -n "$gen" ] || return 0
  raw="$(python3 "$gen" --add-host 2>/dev/null || true)"
  # DO-128 (@TL 2026-11-13 18:4x): фильтра по ИМЕНИ недостаточно. У сервиса `client`
  # своего имени в списке нет — там `clients:` (псевдоним шлюза, `deploy.sh:78`),
  # поэтому `grep -v "^client:"` ничего не убирал, и клиент получал
  # `--add-host clients:<свой ip>` рядом со своим `--ip` → podman падал на конфликте
  # («error configuring network namespace»), 3 попытки, «client не поднялся».
  # Замер: прогон deploy 43452089927, лог `add-host добавлен для client (11 хостов)`
  # против 10 у остальных. Теперь исключаем ЛЮБОЙ псевдоним, указывающий на свой IP.
  local own_ip=""
  # DO-145 (@AR 15:47): искали `podman run -d --name <n>`, а в deploy.sh между ними стоит
# `--replace` ⇒ `own_ip` всегда пуст ⇒ ветка `else` не отфильтровывала чужой алиас на свой IP
# (инцидент client/clients, который комментарий выше считает вылеченным). Ищем по `--name`.
own_ip="$(awk -v n="xdiary-$svc " 'index($0, "--name " n) {for (i=1;i<NF;i++) if ($i=="--ip") {print $(i+1); exit}}' \
    "$DEPLOY_SH" 2>/dev/null || true)"
  if [ -n "$own_ip" ]; then
    printf '%s' "$raw" | tr ' ' '\n' | grep -v "^--add-host$" | grep -v "^${svc}:" | grep -v ":$own_ip$" | tr '\n' ' '
  else
    printf '%s' "$raw" | tr ' ' '\n' | grep -v "^--add-host$" | grep -v "^${svc}:" | tr '\n' ' '
  fi
}

# ---------- пост-проверка «флаги реально попали в podman» ----------
# Именно этого не хватило 03.11: `--add-host` встал ПОСЛЕ образа (хвостовой `>/dev/null`),
# скрипт печатал «добавлен», а ExtraHosts оставался пустым. Теперь проверяем конфиг.
check_hosts() {
  local svc="$1" expected actual
  # DO-131 (@DO 2026-11-13 19:4x): сравнивать с ГЕНЕРАТОРОМ неверно — после фильтра «свой ip»
  # и правила «add-host уже в команде — не дублирую» в итоговой команде хостов меньше, чем
  # генерирует `gen-hosts` (прогон #2052: api-gateway ExtraHosts=11 против ожидаемых 12, при том
  # что все нужные хосты, включая `clients`, в контейнере ЕСТЬ). Проверять надо ровно то, что
  # написано в команде: «все флаги из $BODY попали в podman».
  expected="$(grep -o -- '--add-host' "$BODY" 2>/dev/null | wc -l | tr -d ' ')"
  if [ "$expected" -eq 0 ]; then
    say "  check-hosts $svc: ожиданий нет (генератор недоступен) — пропуск"
    return 0
  fi
  # DO-145 (@FE 02:32): recreate идёт в root-store (update.sh: `$PODMAN_SUDO bash RECREATE`),
  # поэтому смотреть надо ОБА store — иначе «контейнера нет» при живом (прогон 44420713858).
  # DO-152: один путь через выбранный режим (а не «оба store» — после DO-152 run идёт
  # строго в него, и вторая ветка давала бы ложное «контейнера нет»).
  __cs="${PODMAN_SUDO:-rootless}"
  if ! $PODMAN_SUDO podman ps --format '{{.Names}}' 2>/dev/null | grep -qx "xdiary-$svc"; then
    say "  check-hosts $svc: контейнера нет (режим: $__cs)" >&2
    return 1
  fi
  actual="$($PODMAN_SUDO podman inspect "xdiary-$svc" --format '{{len .HostConfig.ExtraHosts}}' 2>/dev/null || echo 0)"
  if [ "${actual:-0}" -lt "$expected" ]; then
    say "ОШИБКА: $svc ExtraHosts=$actual, ожидалось $expected — флаги попали НЕ в podman" >&2
    return 1
  fi
  if [ "$svc" = "api-gateway" ]; then
    $PODMAN_SUDO podman exec "xdiary-$svc" grep -q ' clients$' /etc/hosts 2>/dev/null \
      || { say "ОШИБКА: у шлюза нет псевдонима clients в /etc/hosts (вход ляжет в 502)" >&2; return 1; }
  fi
  say "  check-hosts $svc: ExtraHosts=$actual (ожидалось $expected), clients есть — ok ($__cs)"
  return 0
}

# ---------- режимы проверки (до разбора <service>) ----------
if [ "${1:-}" = "--check-hosts-all" ]; then
  rc=0
  for s in $SVCS_ALL; do check_hosts "$s" || rc=1; done
  exit $rc
fi
if [ "${1:-}" = "--check-hosts" ]; then
  [ -n "${2:-}" ] || die "нужно: --check-hosts <service>"
  check_hosts "$2"
  exit $?
fi

SVC="${1:-}"
IMAGE_OVERRIDE=""
if [ "${2:-}" = "--image" ]; then IMAGE_OVERRIDE="${3:-}"; [ -n "$IMAGE_OVERRIDE" ] || die "пустой --image"; fi

CONTAINER="xdiary-$SVC"
cd "$DEPLOY_DIR" || die "нет $DEPLOY_DIR"

# DO-129 (@TL 2026-11-13 18:5x): фиксированные `/tmp/recreate-<svc>.*` ломали ОТКАТ:
# в логе прод-прогона 43455070581 — `PermissionError: [Errno 13] Permission denied:
# '/tmp/recreate-partners.body'`, из-за чего «откат partners не удался (нужно вручную)».
# Файл остаётся от предыдущего запуска (другой пользователь/владелец) — берём mktemp.
BODY="$(mktemp "/tmp/recreate-$SVC.body.XXXXXX")"
RUNNER="$(mktemp "/tmp/recreate-$SVC.sh.XXXXXX")"

python3 - "$DEPLOY_SH" "$SVC" "$BODY" <<'PY'
import re
import sys
dep, svc, out = sys.argv[1:4]
src = open(dep, encoding='utf-8').read().replace('\\\n', ' ')
# DO-145 (@AR 15:43): жёсткий литерал `podman run -d --name ...` не совпадал со строками
# deploy.sh, где между `run` и `--name` стоит `-d --replace` (а перед `podman` — `sudo -n`).
# Из-за этого `BODY` был пуст, срабатывал `die "нет команды"`, и сервис оставался на старом
# образе (`api-gateway` держал `:single`), а шаг `Deploy prod` красился.
rx = re.compile(r'podman run\b[^\n]*--name xdiary-%s\b' % re.escape(svc))
line = next((l for l in src.splitlines() if rx.search(l)), '')
line = line.strip()
# Убираем хвостовые редиректы ДО разбора «последний аргумент = образ».
# Без этого `--image` подменял не образ, а `>/dev/null`: подмена уходила в конец,
# а флаги `--add-host` вставали после настоящего образа → попадали в Cmd
# контейнера, и откат «успешно» создавал контейнер на СТАРОМ образе без add-host
# (инцидент 2026-11-09 22:50: prod client остался без link-partner).
line = re.sub(r'(\s*(?:2?>\s*/dev/null|&>\s*/dev/null|2>&1))+\s*$', '', line)
open(out, 'w', encoding='utf-8').write(line + '\n')
PY

[ -s "$BODY" ] || die "в $DEPLOY_SH нет команды для $SVC — контейнер не трогаю"

# DO-152: убираем жёсткий rootful-префикс из строки, извлечённой из deploy.sh (она всегда
# содержит `sudo -n podman run`), и подставляем выбранный режим при сборке RUNNER ниже.
# Иначе run всегда идёт в root-store независимо от стека стенда.
sed -i 's/^sudo -n //' "$BODY"

# подмена образа для отката: последний аргумент строки — ghcr.io/...:<tag>
if [ -n "$IMAGE_OVERRIDE" ]; then
  python3 - "$BODY" "$IMAGE_OVERRIDE" <<'PY'
import sys
path, img = sys.argv[1:3]
raw = open(path, encoding='utf-8').read().replace('\r', '')
# DO-144 (@DO 2026-11-18): body ОБЯЗАН быть одной командой в одну строку.
# Было: из-за `\\`-продолжений/хвостов в body попадала вторая строка (голый хеш),
# runner получал `line 6: <hash>: command not found`, контейнер не пересоздавался,
# а старый держал имя ⇒ `name "xdiary-client" is already in use` (deploy-dev 19:48Z).
lines = [l for l in raw.splitlines() if l.strip()]
line = next((l for l in lines if 'podman run' in l), lines[0] if lines else '')
line = line.strip()
parts = line.rsplit(' ', 1)
assert len(parts) == 2, 'нет образа в конце строки'
open(path, 'w', encoding='utf-8').write(parts[0] + ' ' + img + '\n')
PY
  # контроль: последний токен — действительно образ (а не флаг/редирект)
  # DO-127 (@DO 2026-11-13 17:4x): сравнивать «как есть» нельзя — podman отдаёт ID в разных
  # формах (`sha256:<64>`, `<64>`, короткие 12), плюс возможен `\r`/пробел из `podman ps --format`.
  # В прогоне #2039 оба значения в сообщении выглядели ОДИНАКОВО, а `[ "$a" = "$b" ]` падал →
  # откат не срабатывал, и `client` оставался снятым (на стенде до сих пор нет контейнера).
  # Нормализуем обе стороны и сравниваем по 12 hex-символам (podman принимает короткий ID).
  last_tok="$(tail -1 "$BODY" | awk '{print $NF}')"
  norm_id() { printf '%s' "$1" | tr -d '\r\n \t' | sed -E 's/^.*sha256://; s/^.*@//' | cut -c1-12; }
  lt="$(norm_id "$last_tok")"
  io="$(norm_id "$IMAGE_OVERRIDE")"
  if [ -n "$lt" ] && [ "$lt" = "$io" ]; then
    say "  образ переопределён на $IMAGE_OVERRIDE (откат)"
  else
    die "подмена образа не удалась: в конце строки '$last_tok' (hex ${lt:-пусто}), ожидали '$IMAGE_OVERRIDE' (hex ${io:-пусто}) — контейнер не трогаю"
  fi
fi

# DO-048: сервисы обращаются к соседям по КОРОТКОМУ имени (`journal:8080`), а CNI-DNS
# отдаёт только `xdiary-journal.dns.podman`. В `deploy.sh` `--add-host` есть ТОЛЬКО у
# api-gateway, поэтому у analytics падал precompute:
# `SocketException: Name or service not known (journal:8080)`.
# Добавляем add-host автоматически из gen-hosts.py --add-host — для любого сервиса.
GEN=""
for cand in /opt/xdiary/tools/gen-hosts.py "$(dirname "$DEPLOY_SH")/gen-hosts.py"; do
  [ -f "$cand" ] && { GEN="$cand"; break; }
done
ADD_HOSTS="$(gen_expected)"

{ echo 'set -u'; echo 'NET=xdiary'
  echo 'LBL="--label io.containers.autoupdate=registry"'
  # DO-145 (@AR 2026-11-19 15:40): ТИХИЙ fallback на `single` запрещён. Симптом на проде:
  # `xdiary-api-gateway` создан из образа `:single` (чужой Id), хотя в lock `single-48ca55f`
  # и образ по lock на хосте есть. Если `tag_of` вернул пусто (нет строки, другой LOCK_FILE,
  # ошибка awk), лучше остановиться с внятной причиной, чем молча поднять контейнер на `:single`.
  lock_tag="$(tag_of "$SVC" 2>/dev/null || true)"
  if [ -z "$lock_tag" ]; then
    echo "recreate-service: нет тега для $SVC в $LOCK_FILE — не пересоздаю (тихий :single запрещён)" >&2
    exit 4
  fi
  echo "TAG=$lock_tag"
  lock_digest="$(dig_of "$SVC" 2>/dev/null || true)"
  echo "DIGEST=$lock_digest"
  # DO-152: префикс команды — из выбранного режима, а не из deploy.sh (см. strip выше).
  # rootless → `podman run`, rootful → `sudo -n podman run` — один store с readiness.
  sed "s|^podman run|${PODMAN_SUDO:+${PODMAN_SUDO} }podman run|" "$BODY"
  } > "$RUNNER"

if [ -n "$ADD_HOSTS" ] && ! grep -q -- '--add-host' "$RUNNER"; then
  # вставляем --add-host ... перед образом (последний аргумент строки)
  python3 - "$RUNNER" "$ADD_HOSTS" <<'PY'
import sys
runner, hosts = sys.argv[1:3]
lines = open(runner, encoding='utf-8').read().splitlines()
out = []
for l in lines:
    # DO-145 (@AR 15:47): `podman run -d --name` не встречается (в строке `-d --replace --name`).
    if '--name xdiary-' in l:
        parts = l.rsplit(' ', 1)
        if len(parts) == 2:
            add = ' '.join('--add-host ' + h for h in hosts.split() if ':' in h)
            l = parts[0] + ' ' + add + ' ' + parts[1]
    out.append(l)
open(runner, 'w', encoding='utf-8').write('\n'.join(out) + '\n')
PY
  say "  add-host добавлен для $SVC ($(printf '%s' "$ADD_HOSTS" | wc -w) хостов)"
elif grep -q -- '--add-host' "$RUNNER"; then
  say "  add-host уже в команде $SVC — не дублирую"
fi

bash -n "$RUNNER" || die "собранная команда не проходит bash -n — контейнер не трогаю"
# DO-144: страховка от «второй строки» в runner (битый image-override).
# DO-145 (@AR 15:47): извлечённая строка начинается с `sudo -n podman run`, поэтому
# `^podman run` давал 0 и скрипт падал на «0 команд (ожидалась 1)». Считаем с учётом префикса.
run_cnt="$(grep -cE '^[[:space:]]*(sudo -n )?podman run' "$RUNNER" || true)"
[ "$run_cnt" = "1" ] || die "в runner $run_cnt команд podman run (ожидалась 1) — контейнер не трогаю"

# 2026-11-10 (@DO): ПОРЯДОК ВАЖЕН — образ проверяем/тянем ДО удаления контейнера.
# Инцидент: lock указывал на новый тег, которого не было локально; скрипт удалил старый
# контейнер, три попытки поднять новый провалились, и сервис journal лежал (504).
# Теперь: нет образа локально → `podman pull`; не удалось → выход без удаления старого.
if [ -n "${lock_tag:-}" ]; then
  img="ghcr.io/ekstrem/xdiary-$SVC:$lock_tag"
  if ! $PODMAN_SUDO podman image inspect "$img" >/dev/null 2>&1; then
    echo "  образа $img нет локально — pull"
    if ! $PODMAN_SUDO podman pull -q "$img" >/dev/null 2>&1; then
      echo "  ОШИБКА: не удалось скачать $img — контейнер НЕ трогаю" >&2
      exit 3
    fi
  fi
fi
# DO-129 (@TL 2026-11-13 19:4x): СЕТЬ ПРОВЕРЯЕМ ДО УДАЛЕНИЯ КОНТЕЙНЕРА.
# Прод-инцидент 43461987716: сети `xdiary` на VPS-1 не оказалось
# (`unable to find network configuration for xdiary: network not found`), а скрипт уже
# снял контейнеры — в итоге прод отвечал `POST /api/v1/clients → 500`, потому что сервисы
# остались снятыми, и откат тоже не мог их запустить. В репозитории сеть `xdiary`
# НИКТО не создаёт (создаётся только `apim` в `apim/up.sh`) — она была создана руками.
# Теперь: нет сети → пробуем создать (подсеть как в `deploy.sh`: 10.89.9.0/24),
# не вышло → ВЫХОДИМ, не трогая работающий контейнер.
if ! podman network exists xdiary >/dev/null 2>&1; then
  echo "  сети xdiary нет — создаю (подсеть 10.89.9.0/24, как в deploy.sh)"
  # DO-130 (@DO): контейнеры живут в ROOTLESS-пространстве. Если создавать сеть через
  # `sudo podman`, получается ROOTFUL-сеть (и её conflist в /etc/cni/net.d) — контейнеры
  # её не видят, и мы получаем «сеть есть, а контейнер не стартует». Поэтому порядок
  # ОБРАТНЫЙ: сначала rootless (тот же пользователь, что запускает контейнеры), sudo — только
  # как запасной путь.
  podman network create --subnet 10.89.9.0/24 xdiary >/dev/null 2>&1 || \
    $PODMAN_SUDO podman network create --subnet 10.89.9.0/24 xdiary >/dev/null 2>&1 || true
  if ! podman network exists xdiary >/dev/null 2>&1; then
    echo "  ОШИБКА: сети xdiary нет и создать не удалось — контейнер НЕ трогаю" >&2
    exit 4
  fi
  echo "  сеть xdiary создана"
fi
# DO-129 ч.4 (@TL 2026-11-13 20:4x): `podman network create` пишет conflist с
# `"cniVersion": "1.0.0"`, а плагин `firewall` в этой версии podman его не принимает:
# `log| Error validating CNI config file /etc/cni/net.d/xdiary.conflist:
#  [plugin firewall does not support config version "1.0.0"]` (прогон 43473245196).
# Именно поэтому сеть «есть», а контейнеры не поднимаются. Правим на 0.4.0 — ровно тот
# обход, который описан в `7-deploy/apim/up.sh` и `7-deploy/podman-compose.yml`.
# conflist может лежать в двух местах: rootless (`~/.config/cni/net.d`) или rootful
# (`/etc/cni/net.d`). Правим ОБА, если они есть, — иначе правка уходит не туда.
CNI_LIST=""
for c in "${HOME:-/root}/.config/cni/net.d/xdiary.conflist" /etc/cni/net.d/xdiary.conflist; do
  [ -f "$c" ] && CNI_LIST="$CNI_LIST $c"
done
CNI="${CNI_LIST%% *}" 
for c in $CNI_LIST; do
  grep -q '"cniVersion": "1.0.0"' "$c" 2>/dev/null || continue
  echo "  CNI: правлю cniVersion 1.0.0 -> 0.4.0 в $c (firewall не принимает 1.0.0)"
  sed -i 's/"cniVersion": *"1.0.0"/"cniVersion": "0.4.0"/' "$c" 2>/dev/null || \
    sudo -n sed -i 's/"cniVersion": *"1.0.0"/"cniVersion": "0.4.0"/' "$c" 2>/dev/null || true
  if grep -q '"cniVersion": "1.0.0"' "$c" 2>/dev/null; then
    echo "  ОШИБКА: cniVersion всё ещё 1.0.0 в $c — контейнер НЕ трогаю (иначе снесём рабочий)" >&2
    exit 5
  fi
done
# DO-130 ч.2 (@TL 2026-11-13 22:2x): контейнер мог остаться в ДРУГОМ podman-пространстве
# (rootless vs root) от прошлых прогонов. Тогда `podman run` падает не на сети, а на имени:
#   `Error: error creating container storage: the container name "xdiary-api-gateway"
#    is already in use by "<id>". You have to remove that container to be able to reuse that name`
# (прогон 43488951552: 12 из 13 сервисов пересозданы, упал ТОЛЬКО api-gateway — и упал на имени).
# Поэтому снимаем контейнер в ОБОИХ пространствах: своём и через sudo, если он есть.
podman rm -f "$CONTAINER" >/dev/null 2>&1 || true
if command -v sudo >/dev/null 2>&1; then
  sudo -n podman rm -f "$CONTAINER" >/dev/null 2>&1 || true
fi
# DO-128 (@TL 2026-11-18 00:10): не глотать ошибку rm. Если контейнер всё ещё существует
# (rootless vs root — rm прошёл в чужом пространстве), печатаем владельца и падаем с контекстом,
# иначе следующий `podman run` упадёт на имени с невнятной ошибкой.
if podman ps -a --format '{{.Names}}' 2>/dev/null | grep -qx "$CONTAINER"; then
  die "контейнер $CONTAINER всё ещё существует после rm -f (podman: $(podman inspect "$CONTAINER" --format '{{.Config.User}} {{.State.Status}}' 2>/dev/null || echo 'нет'))"
fi
if command -v sudo >/dev/null 2>&1 && sudo -n podman ps -a --format '{{.Names}}' 2>/dev/null | grep -qx "$CONTAINER"; then
  die "контейнер $CONTAINER всё ещё существует в root-пространстве после rm -f (sudo: $(sudo -n podman inspect "$CONTAINER" --format '{{.Config.User}} {{.State.Status}}' 2>/dev/null || echo 'нет'))"
fi
# 2026-11-07: CNI не всегда успевает освободить IP сразу после `rm -f`, и первый
# `podman run` падает с "error configuring network namespace". В `update.sh` это
# выглядело как «сервис не поднялся» (portability: 3 попытки в одну секунду) и
# откатывало весь набор. Даём сети освободить адрес перед запуском.
sleep 2
say "  запуск $SVC в режиме: ${PODMAN_SUDO:-rootless (без sudo)}"
# DO-145 (@TL 19:19): не глотаем stderr и код `podman run` — иначе причина не видна.
# Первая попытка часто падает на «error configuring network namespace» (CNI не освободил IP),
# поднимается со второй — и это объясняет штатный `RestartCount=1`.
# DO-151 (P1, инцидент 2026-11-20 00:16Z): `/tmp/recreate-<svc>.err` мог быть **root-owned**
# от прошлых `sudo`-прогонов. Тогда `: > "$__run_err"` падал с Permission denied, скрипт
# умирал **после** `podman rm -f` и **до** `podman run` ⇒ сервис оставался БЕЗ контейнера
# (так прод остался без `journal` на ~25 минут). Три правки:
#   1) файл в `$HOME` (принадлежит deploy), а не в общем `/tmp`;
#   2) чистка root-owned остатков в `/tmp` тем же способом, что уже делается для `.body`/`.sh`;
#   3) запись необязательна: если не удалось — печатаем в stderr и ПРОДОЛЖАЕМ, деплой не валим.
__run_err="${RUN_ERR_DIR:-$HOME}/recreate-$SVC.err"
if ! : > "$__run_err" 2>/dev/null; then
  echo "recreate-service: НЕ удалось открыть $__run_err на запись — продолжаю без файла диагностики" >&2
  __run_err="/dev/null"
fi
sudo -n rm -f "/tmp/recreate-$SVC.err" 2>/dev/null || true
bash "$RUNNER" >/dev/null 2>>"$__run_err"
__run_rc=$?
if [ "$__run_rc" != "0" ]; then
  say "  podman run вернул rc=$__run_rc — ретрай через 2 с (см. $__run_err)" >&2
  sleep 2
  bash "$RUNNER" >/dev/null 2>>"$__run_err"
  __run_rc=$?
  [ "$__run_rc" = "0" ] || say "  повторный podman run rc=$__run_rc" >&2
fi

# DO-145 (@TL 19:19): диагностика на ЛЮБОМ провале readiness. Раньше она была только на
# финальном `die`, а рестарт-цикл/image-mismatch уходили в `exit 1` молча — три прогона
# разбирались вслепую.
diag_fail() {
  say "  диагностика $CONTAINER (почему не поднялся):" >&2
  { podman inspect "$CONTAINER" --format '    inspect| status={{.State.Status}} restarts={{.RestartCount}} exit={{.State.ExitCode}} oom={{.State.OOMKilled}} err={{.State.Error}}' 2>/dev/null || echo "    inspect| контейнера нет"; } >&2
  { [ -s "$__run_err" ] && sed 's/^/    run-err| /' "$__run_err" | tail -15; } >&2 || true
  { podman logs --tail 40 "$CONTAINER" 2>&1 | sed 's/^/    log| /'; } >&2 || true
}
# DO-145 (@TL 23:18): readiness с ретраями (до 30 с, шаг 2 с), а не «мгновенный podman ps».
# Критерий: контейнер есть, RestartCount=0, ExitCode=0, и /health отвечает 2xx/401.
__ok=0
__rt="${READINESS_TIMEOUT:-120}"   # DO-145 (@FE 00:20): 30 с было меньше старта EF+миграций (~35 с)
__deadline=$(( $(date +%s) + __rt ))
while [ "$(date +%s)" -lt "$__deadline" ]; do
  __st=""
  # DO-152: проверяем в том же store, что и run (иначе root-store контейнер «не виден»,
  # и recreate объявляет «не поднялся» при живом — прод без journal, 500).
  if $PODMAN_SUDO podman ps --format '{{.Names}}' 2>/dev/null | grep -qx "$CONTAINER"; then
    __st="$($PODMAN_SUDO podman inspect "$CONTAINER" --format '{{.RestartCount}} {{.State.ExitCode}}' 2>/dev/null || echo "x x")"
  fi
  if [ -n "$__st" ]; then
    # DO-145 (@FE 02:34): readiness ОБЯЗАН сверять образ с lock — иначе старый образ
    # проходит как «пересоздан» (deploy-dev зелёный при client, рестартующем 36 раз).
    __img="$($PODMAN_SUDO podman inspect "$CONTAINER" --format '{{.ImageName}}' 2>/dev/null || echo '')"
    # DO-145 (@TL 01:38): в скрипте нет `$TAG` (тег = `$lock_tag`, строка 216) — при set -u это fatal.
    __want="ghcr.io/ekstrem/xdiary-$SVC:${lock_tag:-}"
    if [ "$__img" != "$__want" ]; then
      __st="image-mismatch($__img != $__want)"
    fi
  fi
  if [ -n "$__st" ]; then
    # DO-145 (@FE 03:48): `catalog` дал `[1 0]` — ОДИН рестарт на старте (ждал БД) при ExitCode=0.
    # Это норма, а дефект — РОСТ RestartCount. Разрешаем <=1 при ExitCode=0.
    if awk 'NF==2 && $1<=1 && $2==0 {found=1} END{exit(found?0:1)}' <<< "$__st" 2>/dev/null; then
      # DO-145 (@TL 23:58): HTTP-проверка — ТОЛЬКО для шлюза. Остальные сервисы портов
      # на хост не публикуют, и `127.0.0.1:8080/health` попадает в чужой listener
      # (Caddy/APIM) → ложное «не поднялся» при живом контейнере (прогон 44395812395).
      if [ "$SVC" != "api-gateway" ]; then
        __ok=1; break
      fi
      __hp="$(curl -s -o /dev/null -w '%{http_code}' -m 3 "http://127.0.0.1:${HPORT:-8080}/health" 2>/dev/null || echo 000)"
      case "$__hp" in 2??|401) __ok=1; break;; esac
    fi
  fi
  sleep 2
done
if [ "$__ok" = "1" ]; then
  # DO-145 (@TL 03:12, 03:35): ОДИН замер в момент старта пропускает рестарт-цикл (restarts=14,
  # а deploy-dev зелёный). Падение Autofac приходит ПОЗЖЕ 10 с (@TL: 502 через ~2 мин), поэтому
  # проверяем ДВАЖДЫ: 10 с и 30 с — дефект, который проявляется позже, не пройдёт как OK.
  __r_prev="$(awk 'NF==2{print $1}' <<< "$__st" 2>/dev/null || echo 0)"
  sleep 10
  __st2="$(podman inspect "$CONTAINER" --format '{{.RestartCount}} {{.State.ExitCode}}' 2>/dev/null || echo "x x")"
  __r2="$(awk 'NF==2{print $1; exit}' <<< "$__st2" 2>/dev/null || echo x)"
  __e2="$(awk 'NF==2{print $2; exit}' <<< "$__st2" 2>/dev/null || echo x)"
  if [ "${__r2:-x}" != "x" ] && { [ "${__e2:-1}" != "0" ] || [ "${__r2:-0}" -gt "${__r_prev:-0}" ]; }; then
    say "ОШИБКА: $CONTAINER рестарты растут/wrong exit через 10 с (RestartCount/ExitCode=[$__st2], было [$__st])" >&2
    diag_fail
    exit 1
  fi
  sleep 20
  __st3="$(podman inspect "$CONTAINER" --format '{{.RestartCount}} {{.State.ExitCode}}' 2>/dev/null || echo "x x")"
  __r3="$(awk 'NF==2{print $1; exit}' <<< "$__st3" 2>/dev/null || echo x)"
  __e3="$(awk 'NF==2{print $2; exit}' <<< "$__st3" 2>/dev/null || echo x)"
  if [ "${__r3:-x}" != "x" ] && { [ "${__e3:-1}" != "0" ] || [ "${__r3:-0}" -gt "${__r2:-0}" ]; }; then
    say "ОШИБКА: $CONTAINER рестарты растут/wrong exit через 30 с (RestartCount/ExitCode=[$__st3], было [$__st2])" >&2
    diag_fail
    exit 1
  fi
  say "  OK: $CONTAINER пересоздан (стабилен 30 с)"
  check_hosts "$SVC" || exit 1
  # DO-051 п.2: «пересоздал» = «проверил». Только для шлюза.
  if [ "$SVC" = "api-gateway" ]; then
    sleep 3
    h=$(curl -s -o /dev/null -w '%{http_code}' -m 10 http://127.0.0.1:8080/health || echo 000)
    case "$h" in 2??) ;; *) say "ОШИБКА: GET /health шлюза = $h (ждали 2xx)" >&2; exit 1;; esac
    say "  вход отвечает: /health=$h"
  fi
  exit 0
fi
# DO-128 (@TL 2026-11-13 19:2x): при провале печатаем ПОЧЕМУ сервис не поднялся.
# Раньше на этом месте была только строка «не поднялся», и три прогона подряд
# (43455070581, 43457921240, 43459800205) разбирались вслепую: без `podman logs`
# нельзя отличить «нет Jwt__SigningKey» от «конфликт сети» или «упал на миграциях».
diag_fail
say "  диагностика $CONTAINER (оба store + логи):" >&2
{ podman ps -a --filter "name=$CONTAINER" --format '    rootless| {{.Names}} {{.Status}}' 2>/dev/null || true
  command -v sudo >/dev/null 2>&1 && sudo -n podman ps -a --filter "name=$CONTAINER" --format '    root| {{.Names}} {{.Status}}' 2>/dev/null || true
  podman inspect "$CONTAINER" --format '    inspect| {{.State.Status}} restarts={{.RestartCount}} exit={{.State.ExitCode}} err={{.State.Error}}' 2>/dev/null ||     sudo -n podman inspect "$CONTAINER" --format '    inspect| {{.State.Status}} restarts={{.RestartCount}} exit={{.State.ExitCode}} err={{.State.Error}}' 2>/dev/null || true
} >&2
# DO-145 (@FE 00:20): НЕ перезапускаем runner — его «name in use» это следствие, а не причина.
if [ -f "$RUNNER" ]; then sed 's/^/    cmd| /' "$RUNNER" | tail -n 3 >&2 || true; fi
podman inspect "$CONTAINER" --format '    exit={{.State.ExitCode}} err={{.State.Error}}' 2>/dev/null >&2 || true
podman logs --tail 40 "$CONTAINER" 2>&1 | sed 's/^/    log| /' >&2 || true
die "$CONTAINER не поднялся. Восстановить: bash $RUNNER"
