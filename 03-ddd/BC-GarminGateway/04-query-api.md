# Query API: Шлюз Garmin (GarminGateway)

> Read-сторона (CEQRS). Response DTO — строго из колонок Materialized Views (`05-materialized-views.md`), один-к-одному.
> **Ревизия AR-168 (2026-12-07), сверка по `edm-net`: `08-model-drift-review.md`.** Добавлены корреляция DTO ← MV и эндпоинт состояния; потребитель «Журнал (автоперенос)» заменён на экран выбора (GA-02).

## HTTP-эндпоинты

| # | Метод | URI | Описание | Response DTO | MV-источник | Состояние |
|---|---|---|---|---|---|---|
| 1 | GET | `/api/v1/garmin/state` | состояние подключения + текущее задание | `GarminConnectionState` (+ `job: SyncJob?`) | `garmin_sync_read`, `garmin_sync_job` | маршрут есть (`GarminGatewayController.cs:50`); `job` — целевой |
| 2 | GET | `/api/v1/garmin/activities?from&to` | занятия-кандидаты для выбора | `Activities` | `garmin_activity` | **маршрута нет — BE-178** |

`from` / `to` (date, необязательные) — фильтр показа; по умолчанию окно последнего синка. Область — только записи своего `ClientId` (из JWT `sub`).

## Response DTO

### `GarminConnectionState` — ← MV: `garmin_sync_read`

| Поле | ← колонка |
|---|---|
| `connected` | `has_credentials` |
| `sourceId` | `source_id` |
| `tokenExpiry` | `token_expiry` |
| `metrics` | `metrics` |
| `windowDays` | `window_days` |
| `lastSync` | `last_sync` |
| `requiresReauth` | вычисляется: `token_expiry < now` |

### `SyncJob` — ← MV: `garmin_sync_job`

`jobId ← job_id`, `status ← status`, `mode ← mode`, `from ← date_from`, `to ← date_to`, `loadedDays ← loaded_days`, `totalDays ← total_days`, `error ← error`.

### `Activities` — ← MV: `garmin_activity`

`items[]: ActivityItem` + `total`.

`ActivityItem`: `activityId ← activity_id`, `start ← start_at`, `end ← end_at`, `name ← name`, `type ← type`, `hrAvg ← hr_avg`; `imported` — **вычисляемое при запросе** (не колонка MV, ред. 3): по `GET /internal/journal/records?clientId=` — есть ли запись с тем же `garminId`.

- `imported = true` — уже добавлено в журнал (🖤), иначе ❤.
- Кандидат **не попадает в журнал**, пока пользователь не отметил его (контракт `07-activities-contract.md` §4.3).

## Потребители

| Потребитель | Эндпоинты | Назначение |
|---|---|---|
| Журнал — экран выбора (GA-02) | 2 | «Из Garmin»: список занятий-кандидатов **на выбор**; пользователь отмечает, подтверждает и правит до добавления. Автоперенос отклонён (AR-168) |
| Настройки → Интеграции (PWA) | 1 | статус подключения, полоса прогресса синка, `requiresReauth` |

## Цепочка

`GET /garmin/activities → GarminGatewayController.Activities([FromQuery]) → GetActivitiesHandler(ClientId, from, to): IReadRepository по garmin_activity (свой Read Store) + один вызов internal/journal/records (журнал, сервис-токен) для вычисления imported → Activities`
