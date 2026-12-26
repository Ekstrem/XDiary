# XDiary — архитектура как код (ADR-0012, инкрементная модель)

> Норма — `ExInfra/docs/arch/CONVENTION.md`. Владелец модели: **@AR XDiary** (сейчас `owner: xdiary-do` — поправьте).
> Архитектура = инкременты: `current` — указатель на закрытый инкремент; изменения — новый инкремент; закрытие = QG (R8).

## Что здесь уже есть (INC-01, подготовила платформа)

**INC-01 = as-is**, только факты: **состав 11 сервисов** из реестра `grafana/registry/xdiary/` (имена, kind: http/worker, display)
и то, что развёрнуто на платформе (`journal` — карточка `k8s/xdiary/services/journal.yaml`, БД на платформенной PG).
**Связи между сервисами, клиенты, внешние шлюзы — НЕ описаны**: у платформы нет этих фактов, угадывать не стали.

## ADR уже заведены

Ваш ADL `04-architecture/ADL/accepted/` (19 ADR: микросервисы, CEQRS, Event Store, Event Bus, APIM, изоляция…) подключён к порталу через `arch.yaml: adrs[].file` — тексты открываются на `v.lim-rel.ru/arch/xdiary/` → ADR. Ничего переносить не нужно; новые ADR — добавить строку в `adrs[]`.

## Что ждём от @AR XDiary

1. **Проверить INC-01** (`increment/01/model.c4`): состав, имена, kind — по коду. Что неверно — правка в MR.
2. **Создать INC-02**:
   - `cp -r docs/arch/increment/01 docs/arch/increment/02`;
   - описать **потоки** (кто кого вызывает: client ↔ journal/catalog/analytics/…), **клиентов** (web, mobile), **внешние шлюзы** (`apple-health-gateway`, `garmin-gateway` — что и откуда получают), **связь с APIM** (если есть — по FQN `exinfra.apim`), **БД** (какие сервисы какую базу используют);
   - у каждой связи `description`; у новых элементов `metadata.source` (путь в репо);
   - `arch.yaml: increments[] += INC-02 { status: draft }`; `validate -Increment 02` ✓; PR в `main`.
3. **Связь с ADR**: элементы/связи INC-02, реализующие ADR, помечайте `metadata.adr: 'ADR-NNN'` — портал свяжет модель с решением.

## Как обновлять

```bash
pwsh tools/arch/arch.ps1 validate -Increment 02    # по инкременту
pwsh tools/arch/arch.ps1 validate                  # по current
pwsh tools/arch/arch.ps1 impact -Element <FQN>
pwsh tools/arch/arch.ps1 export -Format svg -All   # svg → _render/<dir>/ + manifest.json
```
Рендер для портала делает платформа; если нет `_render/` — портал покажет список вьюх без картинок.

Промпт для агента: https://v.lim-rel.ru/arch/prompt.html · Образец задачи: `ExInfra/docs/arch/prompts/AR-05-dtf-architecture-task.md`.
