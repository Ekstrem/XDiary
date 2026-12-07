# Aggregate Design Canvas: GarminSync

> Bounded Context: Шлюз Garmin (GarminGateway)
> Агрегат: GarminSync
> Профиль: Single-writer (интеграционное состояние)

## 1. Name (Имя)
- **GarminSync** — состояние интеграции с Garmin (учётка, токен, окно синка).

## 2. Description (Описание)
Агрегат владеет конфигурацией и состоянием синка с Garmin.

> **Подключение (backlog G-01/G-06; владелец 2026-11-20 — «нужен диалог ввода токена Garmin в настройках»):** в настройках есть диалог **«Подключить Garmin»**, в который пользователь вставляет **одно значение** — `apiKey`, полученное вне PWA (при наличии — `tokenExpiry`). `oauthToken` человек **не вводит**: это серверный маркер. PWA **не выполняет** OAuth-redirect и не вызывает Garmin API напрямую: после `Connect` синхронизацию выполняет **серверный прокси** (GarminGateway = ACL). Локальный CSV-импорт остаётся **запасным путём**, а не заменой подключения по токену. Контракт: `06-connect-contract.md`.

**Идентификатор агрегата (DF):**
- Составной ключ `<guid, long>` — технический, для **быстрого поиска**. НЕ входит в сущность.

**Сущность (Entity — корень агрегата):**
- **GarminSync** — совокупность признаков, идентифицирующих источник у конкретного клиента:
  - `clientId` (uuid) — чей Garmin (клиент, ADR-021)
  - `sourceId` (string) — «garmin»

**Объект-значения (Value Objects):**
- **Credentials**: apiKey (пользовательский секрет, обязательный), oauthToken (серверный маркер, **не** ввод пользователя), tokenExpiry
- **SyncConfig**: metrics[], windowDays
- **LastSync**: timestamp

**2.2. Состояние (`AnemicModel`) — атрибуты корня агрегата (AR-017).** Сверено с кодом 2026-11-15:
`IGarminSyncAnemicModel` (`Root`, `Credentials`, `SyncConfig`, `LastSync`) + `GarminSyncRoot` (`ClientId`, `SourceId`).

| Атрибут | Тип в коде | Кард. | Обяз. | Задаётся | Инвариант | Источник |
|---|---|---|---|---|---|---|
| `Root.ClientId` | Guid | 1 | **да** | `Link(clientId)` | скоуп владельца; токен/креды одного клиента не используются для другого | ADR-008 |
| `Root.SourceId` | string | 1 | **да** | `Link` | идентификатор пользователя у провайдера; уникален в рамках `ClientId` | US-008 |
| `Credentials` | `ICredentials` (VO) | 1 | **да** | `Link`, `RefreshToken` | **секрет**: хранится только на сервере, в логи и события не попадает (§6 AGENTS) | ADR-021 |
| `SyncConfig` | `ISyncConfig` (VO) | 1 | да | `Configure` | период/типы данных для синхронизации | US-008 |
| `LastSync` | string (timestamp) | 0..1 | нет | `Sync` | монотонно; **курсор инкремента (AR-168)**: пуст → первый синк = 365 дн; иначе окно `[LastSync − 1 дн, now]`. Откат назад ломает инкремент. В коде пишется в момент запуска `Sync` (`Aggregate.cs:68`) — **целевое**: обновляется по завершении задания. Смысл по @DR — «время завершения последнего успешного синка»; при переименовании в коде — `LastSyncCompletedAt` | US-008; 07-activities-contract §2; DR 07.12 (313411db) |
| `LastSyncStartedAt` | string (timestamp) | 0..1 | нет | `Sync` | монотонно; **троттлинг**: `now − LastSyncStartedAt ≥ 300 с`, иначе `RateLimited` → 429 без обращения к Garmin (защита токена, владелец 07.12). **В агрегате (решение @DR, 07.12 16:16):** правило выбора окна — доменное решение, влияющее на поведение `Sync`; агрегат читает своё состояние, а не свою проекцию (иначе циклическая зависимость и нарушение слоёв CEQRS). Не отдельный VO — часть aggregate state | BE-178 |

**2.2.2. Расхождение — статус по решениям 07.12.** `Credentials` лежит в **состоянии агрегата**, то есть попадает в anemic-модель и в события. **Факт:** персональный ключ лежит открытым текстом в событиях, в read-модели и в таблице `garmin_sync_read.api_key` (`GarminGatewayProjection.cs:16`, миграция `20261105170000_AddReadStores.cs:24`). **Вердикт @DR (93da6a1d):** дефект безопасности — Event Store иммутабелен, попавший ключ остаётся навсегда; канонически — `SecretRef` (ключ вне Event Store, в агрегате ссылка). **Решение владельца 20:33 (через @TL, 08fc403d):** «без ротаций», BE-179 (SecretRef) **отклонена**. **Статус в BE-178: защита ключа в агрегате и событиях НЕ меняется** — ключ хранится как сейчас; BE-178 убирает ключ только из read-модели (`HasCredentials`). Шифрование ключа — будущая карточка; при её появлении ключ шифрования — **строго отдельный** от `Jwt:SigningKey` (смешивать auth- и data-ключ запрещено: @DR abf3184f, @TL 853a77dd; попытка @AR допустить это как «компромисс» отозвана — `08-model-drift-review.md` §5.2). Уже записанные события с ключом — принятый риск владельца. До правки в коде требование §6 AGENTS выполняется только дисциплиной.

**AR-016: контракт этого контекста — только `operationId`, без пересказа путей и полей.**
Источник: `04-architecture/api-index.yaml` (гейт `check_api_index.py` сверяет индекс с маршрутами кода).

| Что | `operationId` |
|---|---|
| запись (команда) | `GarminGateway.Connect` |
| запись (команда, deprecated) | `GarminGateway.FetchActivities` — снимается после перевода клиента (FE-058) |
| запись (команда) | `GarminGateway.Sync` |
| чтение | `GarminGateway.State` |

## 3. State Transitions
```
(нет) → [Connect] → Configured
Configured → [Sync] → Configured (запускает задание; LastSync обновляется по его завершении)
Configured → [истёк токен / отказ Garmin auth] → RequiresReauth
RequiresReauth → [Connect с новыми credentials] → Configured
```

## 4. Enforced Invariants
| Инвариант | Описание |
|---|---|
| SingleSourcePerClient | один экземпляр на (клиент, источник) — у каждого клиента свой Garmin-токен |
| TokenTtl | `tokenExpiry` проверяется на каждом Sync; истёкший токен не используется, авто-refresh нет |
| **SyncThrottle** (AR-168) | `now − LastSyncStartedAt ≥ 300 с`, иначе `RateLimited` → `429` без обращения к Garmin; проверяется **до** TokenTtl |
| LastSyncMonotonic | `LastSync` — курсор инкремента: пуст → окно 365 дн, иначе `[LastSync − 1 дн, now]`; меняется только по завершении задания |

## 5. Corrective Policies
| Политика | Триггер | Действие |
|---|---|---|
| ReauthOnExpiry | токен истёк или Garmin отклонил credentials | `requiresReauth=true`; Sync → `400 token_expired`; UI просит новый токен и повторяет Connect |

## 6. Handled Commands (именованные методы)
| Метод | Входные VO |
|---|---|
| `Connect(credentials)` | Credentials |
| `Sync(config)` | SyncConfig |

## 7. Created Events (каждый метод → событие)
| Метод | Событие |
|---|---|
| `Connect` | `GarminConnected` |
| `Sync` | `GarminSynced{jobId, mode: initial\|incremental, from, to}` — запускает фоновое задание: реальный вызов Personal API (обмен ключа → OAuth, кэш 23 ч), загрузка порциями ≤ 30 дн, соматика + занятия-кандидаты. До BE-178 событие фикстивно: наружу сервис не ходит (`GarminGatewayHandlers.cs:45-54`, `HttpClient` в `src/` отсутствует) |
| `FetchActivities` | `GarminActivitiesFetched` — **deprecated (AR-168)**: при сценарии выбора (GA-02) отдельной команды импорта нет; качает `Sync`, журнал получает занятия по отметкам пользователя. Маршрут снимается после перевода клиента (FE-058) |

## 8. Throughput
- Пакетная загрузка (тысячи точек за синк), редкие вызовы.

## 9. Size
- Один агрегат на источник. Снапшоты не нужны.

## 11. Ревизия AR-168 (2026-12-07)
Сверка с кодом по `edm-net` — `08-model-drift-review.md`. Агрегат остаётся агрегатом **настроек подключения**: загружаемые данные (соматика, занятия-кандидаты) **не входят** в `AnemicModel` — это внешние reference-данные с источником истины Garmin, а не доменное состояние (@DR, 93da6a1d: «каноничная граница ES, не отступление»). Состояние задания синка (`SyncJob`) — доменное: запущено / завершено / ошибка с окном — и живёт в ES-событиях. `LastSyncStartedAt` и `LastSync` — часть aggregate state (@DR, 313411db).
