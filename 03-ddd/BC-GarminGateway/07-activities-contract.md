# 07 — Контракт активити: занятия из Garmin → журнал (BE-178 / FE-058)

> **Статус:** проработка @AR по поручению TL (07.12 14:03, владелец: «кнопка ⌚ даёт только тост синка — занятий нет; тротлинг синка обязателен»). Единственный источник по пути «sync → занятия → журнал»; канвасы `02-aggregate-canvas.md` (GarminSync) и `03-ddd/BC-Journal/02-aggregate-canvas.md` (Record) — не дублируются, здесь только связка и то, чего в них нет.

## 0. Факты по коду (`origin/main`, 07.12)

| Что | Факт | Проверка |
|---|---|---|
| `GarminGateway.FetchActivities` | **заглушка**: агрегатный метод вызывается, но занятий не скачивает и в журнал не кладёт; обновляет `LastSync` | `GarminGatewayHandlers.cs:57-75` — handler только `aggregate.FetchActivities(...)`, без вызова Garmin API и без Journal |
| `Journal.StartFromGarmin(StartedAt, DurationMin, GarminId)` | **уже есть** и работает: фабрика `StartFromGarmin`, событие `GarminEntryStarted` → Draft → визард → Complete | `JournalHandlers.cs:31-49`, `JournalController.cs:64` |
| Дубль-защита | **уже есть** (BE-051): повтор по тому же `garminId` → та же запись (id = `existing?.Id`) | `JournalHandlers.cs:40-43` |
| `garminId` в Record | `string?`, VO `Origin(garmin, garminId)` | Journal canvas L38-39, L73 |
| Троттлинг | **нет ни на sync, ни на fetch**; `429` в контракте Garmin отсутствует | `06-connect-contract.md`, `api-index.yaml` L456-468 |
| Маппинг «активити → акт» | **не определён нигде** — какой тип активности Garmin становится актом и чем заполняется `orgasms[]`/`contraceptives[]` | — |

Вывод: **половина пути построена** (журнал умеет принимать занятие и защищать от дублей), нет двух вещей — реального fetch и решения «что считать актом».

## 1. Границы зон

| Кусок | BC | Зона |
|---|---|---|
| Скачивание активити из Garmin API, маппинг → `GarminActivity`, троттлинг | **GarminGateway** | @BE (BE-178) |
| Создание записи журнала из активити, дубль-защита | **Journal** (`StartFromGarmin`) — уже есть | @BE (правки по необходимости) |
| Выбор/автодобавление, тост, клиентский троттлинг | **PWA** | @FE (FE-058) |
| Решение «выбор vs авто», маппинг типов | продукт/архитектура | @AR + @EX |

**Межсервисная связь:** Garmin → Journal — HTTP `POST /api/v1/journal/records/start-from-garmin` (команда, `auth: jwt`). EventBus **не используется** (ADR-005: межсервис — HTTP через шлюз); событие `GarminActivitiesFetched` остаётся внутри GarminGateway.

## 2. Поток

```text
[⌚] PWA ──POST /garmin/fetch-activities──▶ GarminGateway
                                             │ 1. throttle: LastFetchAt + MIN_INTERVAL (per clientId)
                                             │    чаще → 429 {retryAfterSec}
                                             │ 2. credentials: TokenTtl / ReauthOnExpiry (06-connect-contract §3)
                                             │ 3. Garmin API: activities за WindowDays
                                             │ 4. маппинг → GarminActivity[] (§3)
                                             ▼
                       для каждой: POST /journal/records/start-from-garmin  (journal, изнутри сети)
                                             │ dedup по garminId → уже есть (BE-051)
                                             ▼
                                       Draft-записи с garmin=true
PWA ◀──200 GarminFetchResult{ fetched, imported, skippedDuplicate, windowDays, retryAfterSec? }
```

### 2.1 Ответ `fetch-activities` — новый DTO `GarminFetchResult` (заменяет `GarminConnectionState` для этой операции)

| Поле | Тип | Смысл |
|---|---|---|
| `fetched` | int | сколько активити вернул Garmin |
| `imported` | int | сколько создано **новых** Draft-записей |
| `skippedDuplicate` | int | сколько уже было (тот же `garminId`) |
| `recordIds[]` | uuid[] | id созданных/найденных записей — для перехода «открыть занятие» |
| `windowDays` | int | окно, из которого брали (SyncConfig) |
| `lastSyncAt` | string (ISO) | обновлённый `LastSync` |
| `retryAfterSec?` | int | только в 429 |

Почему не `GarminConnectionState`: он описывает **подключение**, а не результат импорта; FE нужен счётчик и ссылки на записи, иначе тост снова будет пустым.

### 2.2 Коды `fetch-activities`

| Код | Когда | Тело |
|---|---|---|
| 200 | успех (в т.ч. `fetched=0` — новых нет) | `GarminFetchResult` |
| 400 | `not_connected` / `token_expired` | `GarminApiError{code,message}` — как в 06-connect-contract |
| 401 | no-token | edm-canon §25 |
| **429** | **троттлинг**: повтор чаще `MIN_INTERVAL` | `GarminApiError{code:"rate_limited", retryAfterSec}` + заголовок `Retry-After` |
| 502 | `upstream_unavailable` (Garmin недоступен) | `GarminApiError` |

Порядок проверок: **429 → 400 → Garmin** (лимитер раньше обращения наружу — иначе троттлинг не защищает токен).

## 3. Маппинг «активити Garmin → акт» (решение нужно от @EX)

Garmin отдаёт activity summary (`activityId`, `activityType`, `startTimeLocal`, `duration`). Запись журнала — **не тренировка**, а акт; слепое копирование создаст мусор в журнале.

| Вопрос | Вариант | Мой ответ |
|---|---|---|
| Какие активити импортировать | все / только «act»-тип / настраиваемый список | **только активити с `activityType` из белого списка** в `SyncConfig.activities[]` (по умолчанию пуст — импорт выключен, пока пользователь не выбрал тип). Предотвращает заливку 50 прогулок в журнал. |
| `startedAt` | `startTimeLocal` | да, как есть |
| `durationMin` | `duration/60` | да |
| `orgasms[]`, `contraceptives[]` | из activeity не выводятся | **не заполняются** — Record остаётся Draft, пользователь дозаполняет (это и есть «выбор») |
| Записи-кандидаты | Draft сразу / отдельный список выбора | **Draft сразу** (`StartFromGarmin` уже создаёт Draft, визард достраивает) — новый экран выбора не строим; в списке записей Draft с `garmin=true` показываются как «из Garmin, заполнить» |

**Продуктовое решение (одно, @EX):** подтверди, что «автодобавление в Draft + дозаполнение визардом» — желаемое поведение, и нужен ли белый список типов (`SyncConfig.activities[]`). Без этого BE-178 не начинает маппинг.

## 4. Троттлинг (защита токена)

| Параметр | Значение | Где живёт |
|---|---|---|
| `MIN_INTERVAL` | **300 с** (5 мин) между `fetch-activities` на клиента | `SyncConfig` / appsettings GarminGateway |
| Ключ | `ClientId` (из JWT) | — |
| Хранение | `LastFetchAt` в `GarminSync` (монотонно, как `LastSync`) | агрегат GarminSync |
| `sync` | тем же лимитом (`LastSyncAt`) — обе операции дёргают Garmin | — |
| Ответ | `429` + `retryAfterSec = MIN_INTERVAL − elapsed` (округление вверх) | `GarminGatewayController` |
| Джиттер | +0–10 % к `MIN_INTERVAL`, чтобы два устройства не синхронизировались | опционально, @BE |
| Счётчик попыток | `FetchAttempts` в read-model, метрика `garmin_fetch_total{result=ok\|rate_limited\|upstream_error}` | Grafana (дашборд Dependencies, Row 1) |

Клиент (FE-058): после 429 — тост «Garmin: не чаще раза в 5 минут», кнопка ⌚ disabled на `retryAfterSec`; повторный клик не шлёт запрос.

**Почему сервер, не только клиент:** клиентский троттлинг обходится второй вкладкой/другим устройством — а токен блокирует Garmin по аккаунту, поэтому лимит обязан быть на сервере (владелец: «чтобы Garmin не блочил токен»).

## 5. Что меняется в канвасах (правки @AR этим же PR)

| Канвас | Правка |
|---|---|
| `BC-GarminGateway/02-aggregate-canvas.md` | `FetchActivities`: «обновляет LastSync» → «скачивает активити за WindowDays, кладёт в Journal через StartFromGarmin, обновляет LastFetchAt; событие `GarminActivitiesFetched{count}`»; новое поле `LastFetchAt` (монотонно, как LastSync); инвариант «FetchAt − предыдущий ≥ MIN_INTERVAL иначе RateLimited» |
| `BC-Journal/02-aggregate-canvas.md` | уточнить `garminId`: уникален **в рамках клиента** (не глобально) — dedup идёт по `(ClientId, GarminId)`; сейчас в коде `existing` ищется по `GarminId` без `ClientId` — **потенциальная дыра** (чужой garminId даёт чужую запись), проверить у @BE в BE-178 |
| `04-architecture/api-index.yaml` | `fetch-activities`: `type: GarminFetchResult`, коды + `429 rate_limited`, `rate_limit: "не чаще 1 раза в 300 с на клиента; порядок: 429 → 400 → Garmin"` |
| `06-connect-contract.md` | строка «FetchActivities возвращает тот же DTO» → ссылка на этот файл §2.1 |

## 6. Критерии приёмки (для BE-178 / FE-058)

- Два `fetch-activities` подряд < 300 с → второй `429` + `retryAfterSec`, **Garmin API не вызывается** (лог/метрика `rate_limited`).
- Повторный fetch после импорта → `skippedDuplicate = fetched`, новых Draft нет.
- `garminId` другого клиента не подхватывается (dedup по `(ClientId, GarminId)`).
- Активити вне белого списка типов не импортируются.
- PWA: тост показывает `imported/skipped`, ссылки `recordIds` открывают Draft.
- Метрики `garmin_fetch_total{result}` видны в Grafana.

## 7. Открытые вопросы

| # | Кому | Вопрос |
|---|---|---|
| 1 | @EX | Автодобавление в Draft + дозаполнение — подтверждение (§3) |
| 2 | @EX | Белый список типов активити в `SyncConfig.activities[]` — нужен ли |
| 3 | @BE | Проверить dedup `StartFromGarmin` по `ClientId` (§5, возможная дыра) — отдельной строкой в BE-178 |
| 4 | @DR | Канон: `LastFetchAt` как монотонное поле рядом с `LastSync` — ок, или вынести throttle в read-model |

---
*@AR, 2026-12-07. Проработка по TL 14:03 (9493890e).*
