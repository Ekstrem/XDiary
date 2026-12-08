# Command API: Шлюз Garmin (GarminGateway)

> Команды → методы агрегата → события. Конвенция EDM/DF — **только POST**.
> **Per-client:** `clientId` берётся из JWT (`sub = clientId`) — каждый клиент подключает свой Garmin (ADR-021).
> **Ревизия AR-168 (2026-12-07), сверка по `edm-net`: `08-model-drift-review.md`.** Добавлена семантика команд и цепочка Request → Command → Aggregate → Event; команда `FetchActivities` снята (дублировала `Sync` и не нужна при сценарии выбора).

## Команды

| Команда | Эндпоинт (факт 6-msa) | Request DTO | Метод агрегата | Событие | Состояние |
|---|---|---|---|---|---|
| Connect | `POST /api/v1/garmin/connect` | `ConnectCommand{credentials: {apiKey, tokenExpiry?}}` | `Connect(credentials)` | `GarminConnected` | маршрут есть; **реального обмена ключа → OAuth нет** (`GarminGatewayHandlers.cs:26-32`) |
| Sync | `POST /api/v1/garmin/sync` | `SyncCommand{config: {metrics}}` | `Sync(config)` | `GarminSynced{jobId, mode, from, to}` | маршрут есть; задание и загрузка — целевые (BE-178) |
| ~~FetchActivities~~ | ~~`POST /api/v1/garmin/fetch-activities`~~ | — | — | — | **deprecated (AR-168)**: снимается после перевода клиента (FE-058) |

Коды ответов и тела ошибок — единственный источник `04-architecture/api-index.yaml` (гейт `check_api_index.py`), здесь не дублируются.

## Цепочка (Connect)

```text
POST /api/v1/garmin/connect {credentials}
  → GarminGatewayController.Connect → ConnectCommand(clientId = sub, credentials)
    → ConnectHandler.Handle
      → GetAggregateWithCompletionAsync(id по (ClientId, SourceId))
      → aggregate.Connect(clientId, credentials, command)
         ValidateCommand<SingleSourcePerClientValidator>
         ValidateState<CredentialsAssertion>, <TokenNotExpiredAssertion>
      → observer → Event Bus → Command DB + Read Store (garmin_sync_read)
```

## Цепочка (Sync)

```text
POST /api/v1/garmin/sync {config: {metrics}}
  → SyncCommand → SyncHandler
      → [порядок проверок] троттлинг → not_connected / token_expired → запуск задания
      → aggregate.Sync(config, command)
         ValidateCommand<GarminConnectedValidator>, <GarminTokenNotExpiredValidator>
         ValidateState<SyncConfigAssertion>
      → GarminSynced{jobId, mode, from, to} → Read Store (garmin_sync_job = running)
      → фоновая загрузка Personal API порциями ≤ 30 дн → SyncJobCompleted → last_sync
```

## Семантика

- **Окно считает сервер:** `LastSync` пуст → **365 дн** (первый синк); иначе `[LastSync − 1 дн, now]`. Поле `windowDays` из запроса принимается и игнорируется (удаляется после перевода клиента).
- **Троттлинг до обращения наружу:** `now − LastSyncStartedAt ≥ 300 с`, иначе `RateLimited` → `429`. Порядок: `429 → 400 (not_connected / token_expired) → Garmin`.
- **Sync не кладёт занятия в журнал.** Он загружает **кандидатов** (`garmin_activity`); запись журнала создаёт только `Journal.StartFromGarmin` по отметке пользователя (GA-02).
- **Загрузка данных — не доменная операция агрегата.** Агрегат `GarminSync` хранит только настройки подключения; загрузка идёт в Application-обработчике, состояние задания — `SyncJob` (канон — `08-model-drift-review.md` §4, @DR).
- **Факт 2026-12-07:** реального вызова Garmin в коде нет (`HttpClient` в `src/` отсутствует). Реализация — BE-178.
