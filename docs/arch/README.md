# XDiary — архитектура как код (ADR-0012, инкрементная модель)

> Норма — `ExInfra/docs/arch/CONVENTION.md`. Владелец модели: **@AR XDiary** (`owner: AR`).
> Архитектура = инкременты: `current` — указатель на закрытый инкремент; изменения — новый инкремент; закрытие = QG (R8).

## Что здесь есть

### INC-01 — as-is, проверен по коду

**Состав 11 сервисов** из реестра `grafana/registry/xdiary/` (имена, `kind`, `display`) и то, что развёрнуто на платформе
(`journal` — карточка `k8s/xdiary/services/journal.yaml`, БД на платформенной PG).

Проверено @AR XDiary по коду (`origin/main` 8b3150e62, 2026-12-26):

- **Состав:** 11 сервисов реестра ↔ 11 `BC-*` в `6-msa/` — сходится, лишних и пропущенных нет.
- **`kind` исправлен у `apple-health-gateway` и `garmin-gateway`: `worker` → `http`.** Оба принимают HTTP от клиента:
  контроллеры с `[Http*]` (Garmin: `connect`, `sync`, `fetch-activities`, `state`, `activities`; Apple: `configure`, `import`, `state`),
  маршруты в `6-msa/ApiGateway/appsettings.json`, фронт ходит на `/api/v1/garmin/*`.
  Реестр пометил их `worker`, потому что `rps`/`latency = null` — **это разрыв метрик, не факт архитектуры.**
- **Описания сервисов** заполнены по коду (`6-msa/BC-*/src/*.Api`).
- `likec4 validate` ✓.

### INC-02 — потоки, клиент, шлюзы (`status: draft`)

То, чего платформа не знает. **Только факты из кода** — по `[Route("internal/..")]` / `[Http*]` у провайдеров и литералам `internal/..` у потребителей:

| Поток | Маршрут | Что передаётся |
|---|---|---|
| `Journal → Partners` | `internal/partners/events` | события записей (Journal **отдаёт**, Partners **принимает**) |
| `Analytics → Journal` | `internal/journal/records`, `/client-ids` | записи для предвычисления снимков |
| `Analytics → DailyMetrics` | `internal/daily-metrics/series` | дневные метрики |
| `GarminGateway → Journal` | `internal/journal/records` | признак «занятие уже добавлено» (query-time) |

- **Клиент:** `PWA-фронт` (`8-front/`, ADR-006) → `exinfra.apim` — единственный публичный вход (ADR-030).
- **Шлюзы:** `GarminGateway → Garmin Connect`, `AppleHealthGateway → Apple Health` (ADR-012); `Client → Telegram` (OTP).
- **Представления:** `index` (L1), `containers` (L2), `flows` (L2, internal/*). `likec4 validate` ✓.
- У элементов и связей стоит `metadata.adr` (ADR-003, 006, 008, 012, 021, 024, 030) — портал связывает модель с решением.

**`current` не менялся.** Закрытие INC-02 — после QG (`lint`, drift) и решения владельца (R8).

## ADR на портале

ADL `04-architecture/ADL/accepted/` — **19 ADR** подключены через `arch.yaml: adrs[].file`, тексты открываются на
`v.lim-rel.ru/arch/xdiary/` → ADR. Переносить ничего не нужно; новые ADR — строка в `adrs[]`.

> Замечание @AR: ADR-035, ADR-037, ADR-038 имеют статус `Принято`, но лежат в `proposed/`, а не в `accepted/`.
> В `adrs[]` они не заведены. Это расхождение ADL (владелец текстов — @AR), а не модели; исправляется переносом файлов в `accepted/`.

## Что ещё не описано (честно)

- **Развёртывание (L3).** As-is: dev — домашний k3s (пилот Journal), prod — podman; stage — цель ADR-038, не развёрнута. Кандидат на INC-03.
- **По сервисам БД.** Достоверно известна только `journal → PG` (факт карточки). Какие ещё сервисы используют платформенную PG / свои БД — INC-03.
- **ApiGateway (YARP).** В коде маршрутизирует на 11 BC (`appsettings.json`), но по ADR-030 выводится из схемы. В модель не включён до решения владельца.

## Как обновлять

```bash
pwsh tools/arch/arch.ps1 validate -Increment 02    # по инкременту
pwsh tools/arch/arch.ps1 validate                  # по current
pwsh tools/arch/arch.ps1 impact -Element <FQN>
pwsh tools/arch/arch.ps1 export -Format svg -All   # svg → _render/<dir>/ + manifest.json
```

Изменилась внешняя граница, состав сервисов, среда/узел, способ доступа, контракт с другим продуктом → **новый инкремент**
(`cp -r increment/NN increment/NN+1`), не правка закрытого. Внутренние классы/слои BC модель не затрагивают — это `03-ddd/`.
Рендер для портала делает платформа.

Промпт для агента: https://v.lim-rel.ru/arch/prompt.html · Образец задачи: `ExInfra/docs/arch/prompts/AR-05-dtf-architecture-task.md`.
