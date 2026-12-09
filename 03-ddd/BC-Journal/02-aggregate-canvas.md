# Aggregate Design Canvas: Record (Запись / Акт)

> Bounded Context: Журнал интимной активности (Journal)
> Агрегат: Record
> Профиль: Single-writer (пара, локальная PWA)

## 1. Name (Имя)
- **Имя:** Record (Запись / Акт).
- **Создаётся когда:** пользователь начинает фиксацию акта — **вручную** (визард) или **из импортированного занятия Garmin**.
- **Завершается когда:** удаление записи или полная очистка данных.

## 2. Description (Описание)
Агрегат защищает целостность одной фиксации акта. Read-model: IndexedDB `records` (после E1 — MV).

**2.1. Идентификатор и корень (DF):**
- Составной ключ `<guid, long>`: `guid` идентифицирует агрегат, `long` — версия. Даёт фреймворк
  (`IAggregateRoot`), **доменным полем не является** — поэтому в таблице ниже его нет.
- Корень: `IRecordRoot : IAggregateRoot<IRecord>`. Состояние — `AnemicModel` (контейнер VO, фабричный `Create`).

**2.2. Состояние (`AnemicModel`) — атрибуты корня агрегата.** Это и есть ответ на «какие поля у агрегата»:

| Атрибут | Тип | Кард. | Обяз. | Задаётся | Инвариант | Источник |
|---|---|---|---|---|---|---|
| `state` | enum `Draft` \| `Recorded` \| `Deleted` | 1 | да | фабрики → `Complete()` → `Delete()` | см. §3 (переходы) | — |
| `clientId` | uuid | 1 (новые) | да | из JWT `sub`, **не из тела** | RecordOwnedByClient, AuthorFromToken | ADR-024 |
| `partners[]` | uuid[] (в транспорте — строка; см. §2.6.1) | 0..N | нет (0 = соло) | `AddPartner` / `RemovePartner` | PartnersCardinality, PartnersAreParticipants | US-02 |
| `startedAt` | datetime (`YYYY-MM-DDTHH:mm`) — в транспорте строка ISO, в проекции/DTO строка (см. §2.6.1) | 1 | да (до `Complete`) | `SpecifyWhen` / `StartFromGarmin` | WhenRequired | US-01 |
| `durationMin` | int | 1 | да (до `Complete`) | `SpecifyDuration` | DurationPositive (≥ 1) | US-06 |
| `place` | string? | 0..1 | нет | `SpecifyPlace` | — | US-03 |
| `positions[]` | string[] | 0..N | нет | `AddPositions` | — | US-04 |
| `tags[]` | string[] | 0..N | нет | `AddAccessories` | — | US-05 |
| `costumes[]` | string[] | 0..N | нет | `AddAccessories` | — | KS-02 |
| `toys[]` | string[] | 0..N | нет | `AddAccessories` | — | IT-02 |
| `fantasies[]` | string[] | 0..N | нет | `AddAccessories` | — | FZ-03 |
| `contraceptives[]` | string[] | 0..N | нет | `RecordContraception` | — | CP-01 |
| `contraceptiveCount` | int | 1 (если контрацепция указана) | нет | `RecordContraception` | ≥ 0 | CP-01 |
| `orgasms[]` | `{participant, count, types[], rating}` | 0..N | нет | `RecordOrgasms` | RatingRange (0..5), participant уникален | US-07 |
| `garmin` | bool | 1 | да (default `false`) | `StartFromGarmin` | GarminPrefilled | инк. 3 |
| `garminId` | string? | 0..1 | нет | `StartFromGarmin` | GarminPrefilled; **уникален в рамках `ClientId`** (dedup по паре `(ClientId, GarminId)` — BE-051); глобальная уникальность не требуется | инк. 3; контракт импорта — `03-ddd/BC-GarminGateway/07-activities-contract.md` |
| `createdAt` | datetime | 1 | да | фреймворк (при создании) | — | — |
| `updatedAt` | datetime | 1 | да | фреймворк (каждая запись) | — | — |
| `deletedAt` | datetime? | 0..1 | нет | `Delete()` | ставится вместе с `state=Deleted` | — |

**AR-016: контракт этого контекста — только `operationId`, без пересказа путей и полей.**
**2.2.1. Как атрибут попадает в агрегат через API (AR-016: ссылки на `operationId`, без пересказа контракта).**
Пути, коды ответов, тела запросов здесь **не дублируются** — единственный источник: `04-architecture/api-index.yaml`
(правило: канвас описывает **модель**, контракт описывает **API**; расхождение лечится ссылкой, а не вторым текстом).

| Атрибут | `operationId` (запись) | Примечание |
|---|---|---|
| `state` | `Journal.Complete`, `Journal.Delete`; создание — `Journal.StartManualEntry` / `Journal.StartFromGarmin` | переходы см. §3 |
| `clientId` | — (не поле тела) | из JWT `sub` во всех командах/запросах, ADR-024 |
| `partners[]` | `Journal.AddPartner`, `Journal.RemovePartner` | участник ≠ владелец (§2.5) |
| `startedAt` | `Journal.SpecifyWhen`, `Journal.StartFromGarmin` | |
| `durationMin` | `Journal.SpecifyDuration` | |
| `place` | `Journal.SpecifyPlace` | |
| `positions[]` | `Journal.AddPositions` | |
| `tags[]`, `costumes[]`, `toys[]`, `fantasies[]` | `Journal.AddAccessories` | одна команда на все четыре набора |
| `contraceptives[]`, `contraceptiveCount` | `Journal.RecordContraception` | |
| `orgasms[]` | `Journal.RecordOrgasms` | |
| `garmin`, `garminId` | `Journal.StartFromGarmin` | |
| `createdAt`, `updatedAt` | — | ставит фреймворк, не API |
| `deletedAt` | `Journal.Delete` | вместе с `state=Deleted` |

**Чтение:** `Journal.List` (список), `Journal.Get` (по id), `Journal.Recent` (последняя запись),
`Journal.Places`, `Journal.Fantasies` (подсказки), `Journal.ListAll` (внутренний контур для Analytics).
Владение при чтении и записи: чужой `id` → **`404`** (неотличим от несуществующего — `edm-canon` §21), не найден → `404`, без токена → `401` (код проверен, см. `verification`
у операций в индексе).

**2.3. Объекты-значения (VO):** атрибуты выше — поля `AnemicModel`; VO группируют их для методов и валидации
(каждый — иммутабельный, фабрика `Create`):
`Duration(durationMin)` · `Place(place)` · `Positions(positions[])` · `Accessories(costumes[], toys[], fantasies[], tags[])` ·
`Contraception(contraceptives[], contraceptiveCount)` · `Orgasms(orgasms[])` · `When(startedAt)` · `Origin(garmin, garminId)`.

**2.6.1. Контрактный эталон первой генерации Journal (AR-163-эталон, @AR 2026-11-24, по запросу @DR QG-704/705).**
Единый источник для verified reference и поведенческих QG — **рабочий `BC-Journal` в `origin/main`**:

1. **`partnerId` — строка в транспорте.** `AddPartnerCommand(Guid AggregateId, string PartnerId)` и
   `RemovePartnerCommand(..., string PartnerId)` (`JournalCommands.cs:12-13`); маршрут
   `records/{id}/partners/{partnerId}` принимает `string`. Домен и хранение считают её непрозрачным
   идентификатором партнёра: формата Guid API не требует, и **не должен требовать** — источник идентичности
   партнёра — BC-Partners. Эталон QG: тип параметра — `string`.
2. **`startedAt` — строка ISO в команде и в read-модели.** Команда принимает `string` (`SpecifyWhen`,
   `StartFromGarmin`), `JournalReadModel.StartedAt` — `string`. Формат — `YYYY-MM-DDTHH:mm` (локальное
   время, см. `01-context-canvas.md` §7). DateTimeOffset как тип API **не используется** — сериализация
   остаётся за строкой, а часовой пояс не входит в контракт. Эталон QG: тип — `string`, формат ISO.
3. **`Journal.List` по умолчанию — все неудалённые, без фильтра по state.**
   `ListRecordsHandler`: `x.ClientId == r.ClientId && !x.Deleted` — то есть и `Draft`, и `Recorded`;
   `Deleted` всегда исключён (`JournalQueries.cs`, BE-094). Фильтр «только Recorded» — отдельная
   операция, не режим по умолчанию. Эталон QG: предикат списка = владелец И не Deleted.

Расхождение эталона с кодом — дефект кода (BE), расхождение кода с эталоном на уровне типов —
дефект эталона (этот файл меняет @AR). Проверка: `git show origin/main:<файл>` по ссылкам выше.

**2.4. Что НЕ хранится в агрегате (и почему):**
- **Имя/пол партнёра** — живут в `Partner` (иначе одно имя в двух местах и расходится, ADR-024);
- **Список участников отдельным полем** — он **производный**: «я» (неявно) + `partners[]`; дублировать нельзя;
- **Автор отдельным полем** — автор и есть `clientId`;
- **Аналитика (сводки/тренды)** — MV в `BC-Analytics`, не состояние записи;
- **Соматика** — `SomaticSeries`/`DailyMetrics`, ссылки по времени, не встраиваются.

**2.5. Владение и участие.** Владелец записи — **клиент-автор** (`clientId`); участники акта — «я» (неявный)
+ `partners[]`. **Партнёр — участник, не владелец:** доступа к записи не получает (ADR-024; `01-entity-map.md`).

**2.7. Справочник партнёров — проекция для истории (E1, вариант (б) из `BC-Partners/02` §11).**
Журнал хранит **только `id`** участников (`JournalReadModel.Partners`), имена не хранятся (§2.4). Пока партнёр активен,
имя резолвится из `GET /partners`; после мягкого удаления — нет. Проекция закрывает это **без второго источника правды**:
она **производна от событий**, а не поле в записи.

| Событие | Действие проекции `partners_directory` |
|---|---|
| `PartnerRegistered` | вставить строку (`partnerId`, `clientId`, `name`, `gender`, `deletedAt = null`) |
| `PartnerRenamed` | обновить `name` |
| `PartnerProfileUpdated` | обновить `gender` / `photo` / `notes` (что нужно для отображения) |
| `PartnerRemoved` | **выставить `deletedAt`**, строку **не удалять** |

**Три обязательных правила (иначе проекция станет проблемой, а не решением):**
1. **Только upsert по `partnerId`, никаких `DELETE`** — иначе replay/пересборка «потеряет» удалённых, и история снова осиротеет.
2. **Идемпотентность и порядок:** применять по версии агрегата (`version`), последняя запись побеждает; повторное событие
   не меняет результат (два `PartnerRemoved` подряд = один и тот же флаг).
3. **Скоуп по `clientId`:** резолв имени — **только среди строк своего клиента**. Иначе при совпадении/утечке `id`
   запись одного клиента покажет имя партнёра другого; это приватность, а не косметика.

**Чтение:** `Journal.List` / `Journal.Get` / `Journal.Recent` отдают записи как есть (ids); имя резолвится из справочника.

**Цепочка резолва (порядок обязателен, @FE 0.88):** справочник → **успешно загруженный** список `GET /partners` → заглушка.

**Три исхода, и они НЕ равны друг другу (важно для текста в UI):**

| Что известно | Что показываем | Почему так |
|---|---|---|
| строка есть в справочнике, `deletedAt != null` | **«удалённый партнёр»** | это **утверждение**: мы знаем, что он удалён |
| строка есть (в справочнике или списке), `deletedAt == null` | имя | нормальный случай |
| нигде не найдено (проекция/список отстали, партнёр только что создан) | **«участник недоступен»** + повтор загрузки, **не** «удалённый» | «не найден» ≠ «удалён»: выдавать удаление там, где мы не знаем, — соврать пользователю и спрятать настоящий дефект |

Правило одной строкой: **«удалён» — это факт из данных, а не значение по умолчанию.**

**Как имя попадает в ответ — решение (@AR 2026-11-13, до реализации проекции).** Факт: `JournalReadModel` **не содержит имени**
(только `Partners: IReadOnlyList<string>` — идентификаторы), то есть сегодня «история резолвится» **только в браузере**,
и любой другой потребитель получает `id`. Это негодно: экспорт (`Portability`), аналитика и будущий APIM-портал
увидят идентификаторы, а не историю. Поэтому:

| Вариант | Оценка |
|---|---|
| (A) **резолв на сервере:** ответ журнала содержит `partners` (ids) **и** производное поле с отображаемыми именами, собранное из `partners_directory` | **выбран**: один раз решено — всем потребителям; контракт меняется **аддитивно** (новое поле, старые не ломаются) |
| (B) резолв на клиенте (как сейчас) | отвергнут: каждый потребитель реализует сам, экспорт/аналитика теряют имена, а «удалённый партнёр» становится обязательным знанием каждого клиента |
| (C) имя в записи (денормализация в агрегат) | отвергнут: возвращает «одно имя в двух местах» (§2.4) и расходится при переименовании |

**Следствия для E1:** проекция `partners_directory` (§ниже) — не только справочник для UI, но и **источник имён для ответа**;
`Journal.List/Get/Recent` получают аддитивное поле с именами (или `null` для неизвестных), а `Partners` с `id`
**остаётся** для совместимости. Frontend-цепочка резолва (`BC-Partners/02` §11) после этого нужна только как страховка
при отставании проекции — и не должна становиться основным путём.
**Пересборка:** справочник восстановим из потока событий — это и есть причина, по которой он проекция, а не поле.

**2.6. Легаси-строки без владельца — ✅ ВЫПОЛНЕНО: зачищено (слово владельца).** Решение владельца
(2026-11-03 18:28 «историю можно смело чистить», 18:42 «зачищай!»): **бэкфилл не делаем, легаси-строки удаляем**.

**Факт исполнения на проде (@DO, 2026-11-11 12:10, задача `DO-057`):**
1. **Бэкап:** `pg_dump -Fc` → `journal-20261103T154616Z.dump`, **4 427 байт**, `sha256[:16]` зафиксирован,
   дамп проверен `pg_restore -l` (TABLE DATA `records`);
2. **До:** всего **7** строк, из них без владельца **6** (все уже `Deleted = true`), с владельцем **1**;
3. **Удаление:** `DELETE FROM records WHERE "ClientId" IS NULL` → **DELETE 6** (удалённых и безвладельцев — только они);
4. **После:** всего **2**, без владельца **0**, с владельцем **2**; новая запись видна только владельцу
   (список 1, своя → **200**, аноним → **401**, чужая → **`404`**).

> **Уточнение по масштабу (важно, чтобы не пугать себя цифрой):** **2394 строки** без владельца — это **dev**,
> тестовый контур; отдельного решения на них не нужно. На **проде** история была 7 строк, потеря — 6 **уже удалённых**.
> То есть «журнал опустеет» на проде означало бы «пропали 6 удалённых строк», а не «вся история».

> Это тот же класс, что G1 в `04-architecture/edm-debt-plan.md` («переход без миграции данных оставляет историю
> за стеклом»), но решение обратное: там историю переносили, здесь — **сознательно начинаем с чистого листа**.
> Важно, что это **записанное решение владельца**, а не побочный эффект включения приватности.

## 3. State Transitions (Переходы состояний)
```
(нет) → [StartManualEntry] → Draft ─┐
(нет) → [StartFromGarmin] → Draft ─┤→ [шаги визарда] → Draft → [Complete] → Recorded
Recorded → [Delete] → Deleted
```

## 4. Enforced Invariants (Обязательные инварианты)
| Инвариант | Описание |
|---|---|
| RecordOwnedByClient | у новой записи `clientId` = клиент-автор из JWT `sub`; `NULL` — только легаси-строки (не отдаются) |
| **ClientIdMustBePersisted** | **фабрика обязана присвоить `ClientId`**: сигнатура `StartManualEntry(clientId)` / `StartFromGarmin(…, clientId)` без присваивания = параметр, который «приняли и выбросили» (дефект 2026-11-10: модель, маппер и фильтр чтения готовы, а запись создавалась с `ClientId = null` → пустой журнал и 403 на свою запись). **Тест агрегата обязан проверять `Model().ClientId == clientId`**, а не только успех вызова — иначе такой разрыв проходит сквозь юнит-тесты |
| AuthorFromToken | `clientId` берётся из токена; попытка задать владельца телом запроса игнорируется/отклоняется |
| PartnersAreParticipants | `partners[]` — участники акта; владение записью они не получают |
| PartnersCardinality | partners[] — 0..N (0 = соло, без партнёра) |
| WhenRequired | startedAt обязателен до `Complete` |
| DurationPositive | durationMin ≥ 1 |
| RatingRange | rating ∈ 0..5 |
| GarminPrefilled | `StartFromGarmin` предзаполняет startedAt / durationMin / garminId |

## 5. Corrective Policies (Компенсирующие действия)
| Политика | Триггер | Действие |
|---|---|---|
| JournalRefresh | любое событие записи | перерисовать журнал |
| AnalyticsNotify | RecordCompleted | событие «акт записан» → Аналитика |

## 6. Handled Commands (методы агрегата — по экранам визарда/CJM)
| Метод (код) | Экран (CJM) | Входные VO |
|---|---|---|
| `StartManualEntry()` | фабрика — ручная запись | — |
| `StartFromGarmin(activity)` | фабрика — импорт занятия Garmin | GarminActivity |
| `SpecifyWhen(startedAt)` | «Дата» | When |
| `AddPartner(partnerId)` | «Партнёр» | partnerId |
| `RemovePartner(partnerId)` | «Партнёр» | partnerId |
| `SpecifyPlace(place)` | «Место» | Place |
| `AddPositions(positions)` | «Позы» | Positions |
| `AddAccessories(costumes, toys, fantasies, tags)` | «Аксессуары» | Accessories |
| `RecordContraception(contraceptives, count)` | «Контрацепция» | Contraception |
| `SpecifyDuration(durationMin)` | «Длительность» | Duration |
| `RecordOrgasms(orgasms[])` | «Оргазмы» | Orgasms |
| `Complete()` | «Итог» | — |
| `Delete()` | — | — |

## 7. Created Events (Порождаемые события)
Каждый метод порождает доменное событие, **соразмерное названию метода** (через нотификатор доменных сообщений DF):

| Метод | Событие |
|---|---|
| `StartManualEntry` | `ManualEntryStarted` |
| `StartFromGarmin` | `GarminEntryStarted` |
| `SpecifyWhen` | `WhenSpecified` |
| `AddPartner` | `PartnerAdded` |
| `RemovePartner` | `PartnerRemoved` |
| `SpecifyPlace` | `PlaceSpecified` |
| `AddPositions` | `PositionsAdded` |
| `AddAccessories` | `AccessoriesAdded` |
| `RecordContraception` | `ContraceptionRecorded` |
| `SpecifyDuration` | `DurationSpecified` |
| `RecordOrgasms` | `OrgasmsRecorded` |
| `Complete` | `RecordCompleted` |
| `Delete` | `RecordDeleted` |

## 8. Throughput (Пропускная способность)
- Частота: единицы в день (одна пара).

## 9. Size (Размер)
- Событий за жизнь: 1..N (по одному на каждый вызванный метод).
- Снапшоты: не нужны.
- **Где текущее состояние:** сейчас — таблица `records` (state-персистентность); после перехода на Event Sourcing
  (E1 из `04-architecture/edm-debt-plan.md`) состояние восстанавливается **из событий**, а `records` станет read-model.
