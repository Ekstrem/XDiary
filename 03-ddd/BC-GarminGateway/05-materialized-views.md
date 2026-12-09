# Materialized Views: Шлюз Garmin (GarminGateway)

> **Ревизия AR-168 (2026-12-07), сверка по `edm-net`: `08-model-drift-review.md`.** Прежняя редакция («Шлюз не хранит постоянных данных — отдаёт DTO наружу»; `GarminSynced` → «отдать соматику → SomaticSeries»; `GarminActivitiesFetched` → «отдать занятия → Журнал») **отозвана**: read store в коде есть (`ReadDbContext`, таблица `garmin_sync_read`), а события агрегата данных не переносят — они несут только настройки подключения (`GarminGatewayProjection.cs`). Данные больше не «отдаются» в Журнал событием: Журнал читает кандидатов через Query и создаёт запись только по отметке пользователя (GA-02).

## Обзор проекций

| # | Таблица | Тип | Class | Обслуживает Query API | Состояние |
|---|---|---|---|---|---|
| 1 | `garmin_sync_read` | основная | `GarminSyncReadModel` | `GET /garmin/state` | **есть** |
| 2 | `garmin_sync_job` | специализированная | `GarminSyncJobReadModel` | `GET /garmin/state` (`job`) | целевая (BE-178) |
| 3 | `garmin_activity` | append-only + флаг | `GarminActivityReadModel` | `GET /garmin/activities` | целевая (BE-178) |

Соматика (SomaticSeries / DailyMetrics) — отдельные MV потребителя, проектируются в его контексте; здесь только источник загрузки.

## 1. `garmin_sync_read`

**Class:** `GarminSyncReadModel` · **PK:** `id`

| Колонка | Тип | Источник (событие → VO) | Query API DTO |
|---|---|---|---|
| `id` | uuid | `Root` | — |
| `version` | bigint | версия события (stale-skip) | — |
| `client_id` | uuid | `GarminConnected` → `Root.ClientId` | — |
| `source_id` | text | `Root.SourceId` | `GarminConnectionState.sourceId` |
| `has_credentials` | bool | `Credentials` (наличие) | `GarminConnectionState.connected` |
| `token_expiry` | text | `Credentials.TokenExpiry` | `GarminConnectionState.tokenExpiry` |
| `metrics` | text[] | `GarminSynced` → `SyncConfig.Metrics` | `GarminConnectionState.metrics` |
| `window_days` | int | `SyncConfig.WindowDays` | `GarminConnectionState.windowDays` |
| `last_sync` | text | `LastSync` | `GarminConnectionState.lastSync` |
| `last_sync_started_at` | text | `LastSyncStartedAt` (AR-168) | — |

**Приватность (AR-168, D7):** колонка `api_key` и поле `ApiKey` в read-модели **удаляются** — ключ не хранится в Read Store; для `connected` достаточно `has_credentials`. До правки поле существует (`GarminSyncReadModel.cs:13`, миграция `20261105170000_AddReadStores.cs:24`).

## 2. `garmin_sync_job` (целевая)

**Class:** `GarminSyncJobReadModel` · **PK:** `job_id` · **IX:** `(client_id, started_at desc)`

| Колонка | Тип | Источник | Query API DTO (`SyncJob`) |
|---|---|---|---|
| `job_id` | uuid | `GarminSynced.JobId` | `jobId` |
| `client_id` | uuid | `Root.ClientId` | — |
| `status` | text | `GarminSynced` → `running`; `SyncJobCompleted` → `done/failed` | `status` |
| `mode` | text | `initial` / `incremental` | `mode` |
| `date_from` / `date_to` | date | окно задания | `from` / `to` |
| `loaded_days` / `total_days` | int | прогресс | `loadedDays` / `totalDays` |
| `error` | text? | `SyncJobCompleted.Error` | `error` |
| `version` | bigint | версия события | — |

## 3. `garmin_activity` (целевая)

**Class:** `GarminActivityReadModel` · **PK:** `id` · **UX:** `(client_id, activity_id)`

| Колонка | Тип | Источник | Query API DTO (`ActivityItem`) |
|---|---|---|---|
| `client_id` | uuid | владелец | — |
| `activity_id` | text | внешний id занятия Garmin | `activityId` |
| `start_at` / `end_at` | timestamptz | Garmin activity | `start` / `end` |
| `name` | text | Garmin activity | `name` |
| `type` | text | Garmin activityType | `type` |
| `hr_avg` | float? | Garmin | `hrAvg` |
| ~~`imported`~~ | — | **колонки нет** (ред. 3, развилка В3): `imported` вычисляется при запросе, в MV не хранится | `imported` (вычисляемое) |
| `version` | bigint | версия события | — |

## Проекционные правила (событие → действие)

| Событие | Действие | Затронутые колонки |
|---|---|---|
| `GarminConnected` | upsert `garmin_sync_read` | `client_id, source_id, has_credentials, token_expiry` |
| `GarminSynced{jobId, mode, from, to}` | insert `garmin_sync_job` (`status=running`); upsert `last_sync_started_at` | п.2 |
| `SyncJobCompleted` (целевое) | update `garmin_sync_job` (`done/failed`); **обновить `last_sync`** — только по завершении, иначе незавершённый синк сдвинет курсор | `status, error, loaded_days`; `last_sync` |

## Правила

- Кандидат **не создаёт** запись журнала — только `Journal.StartFromGarmin` по отметке пользователя.
- **`imported` не кэшируется** (ред. 3, развилка В3 плана BE-178): вычисляется на query-стороне при `GET /garmin/activities` — запрос `GET /internal/journal/records?clientId=` (сервис-токен; маршрут существует: `InternalJournalController.cs:16-24`, так уже читает Analytics — `AnalyticsPrecomputeService.cs:55`), признак — наличие записи с тем же `GarminId`. Исходящую связку Journal → GarminGateway **не заводим** (publishera ради кэша нет). Read-side чтение чужой MV не влияет на команду — допустимо по CEQRS; канон — @DR.
- Сырые точки соматики — append-only поток с внешним источником (не ES-событие на точку); канон — вопрос @DR, `08-model-drift-review.md` §4.
- Идемпотентность: `WHERE version < @event.version`.
