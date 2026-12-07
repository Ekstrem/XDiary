# Проверка подозрений NET-01…NET-07 в DigiTFactory.Libraries — 2026-12-01

**Автор:** @DR, по просьбе владельца. **Источник подозрений:** `Chat/df-review/net-bug-prompts.md` (статический аудит).
**Что сделано:** каждое подозрение сверено с кодом `master` `d2c0c52` и проверено стендом на **опубликованных**
пакетах (SeedWorks 0.9.5, EventBus.Kafka 0.1.1, EventBus.Postgres 0.1.1, CommandRepository.Postgres 0.4.0).
Версии `master` совпадают с опубликованными. Исходники библиотеки не менялись.

**Метод.** (1) Чтение кода по указанным файлам. (2) Стенд `df-review/2026-12-01-net-bugs-repro/`: 12 тестов,
`xunit.console` 2.9.2, реальный PostgreSQL 17.12 (одноразовый кластер). Девять тестов формулируют ожидаемое по
контракту поведение и **падают**; три контрольных проходят. Фактические значения — в таблицах ниже.

## Итог

| ID | Подозрение | Вердикт | Чем доказано | Задевает XDiary (`origin/main` f35690339) |
|---|---|---|---|---|
| NET-01 | failed `ValidateModel` → `Success` | **Подтверждён** | Стенд: `Result=Success; Reason=[]` (контроль: проходящий валидатор → `Success`) | Нет: 0 использований `AggregateBusinessOperation` в `6-msa` |
| NET-02 | VO сериализуются голым `JsonSerializer` → `{}` | **Подтверждён** | Стенд: `{"Partner":{}}` в обоих пакетах; контроль штатным `IValueObjectSerializer` сохраняет payload | Нет: пакеты не используются |
| NET-03 | Kafka: commit после ошибки/без обработчика, порядок, Stop | **Подтверждён по коду**; на брокере не гонял | Код + `DomainEventEnvelope.IsPublic=False` в опубликованной сборке | Нет |
| NET-04 | Postgres outbox: UPDATE при открытом reader, `Task<Task>`, failed handler → processed | **Подтверждён** | Стенд на PostgreSQL: строка не обработана, `NpgsqlOperationInProgressException`; `_pollingTask` — `Task<Task>`; `StopAsync` 52 мс | Нет |
| NET-05 | Snapshot/StateOnly — TODO; нет optimistic lock | **Подтверждён** | Стенд: снапшотов 0, `GetById` → 0 моделей; StateOnly хранит diff; дубль версии → `DbUpdateException`/23505 без типизированного конфликта | **Частично**: Snapshot/StateOnly не используются, но 10 `*EventStoreHandler` сохраняют событие без проверки acted-on версии |
| NET-06 | Mongo: TODO/потеря состояния | **Подтверждён по коду**; Mongo не гонял | Код: все чтения `TODO` → пусто/`default` | Нет |
| NET-07 | публикация без исполняемых проверок | **Подтверждён** | 12 workflows: 0 `pull_request`, 0 `workflow_call`, 0 `dotnet test`; 48 классов анализаторов, 0 проектов с `Microsoft.CodeAnalysis.Testing` | Да: все пакеты, включая SeedWorks 0.9.5, публикуются без тестов в CI |

## Детали

### NET-01 — `AggregateBusinessOperation`: провал валидации возвращает Success

`Source/TacticalPatterns/AggregateBusinessOperation.cs:40-45` — при `!_validator.ValidateModel(model)`
создаётся `new AggregateResultException<…>(failedData)` **без specifications**.
`Source/Result/AggregateResultException.cs:31-34`: `Result => _assertions.Result ? Success : Exception`;
`Source/Operations/BusinessOperationValidator.cs:33`: `Result => _validators.Values.All(p => p)` — `All` на пустом
наборе даёт `true`.

Стенд (SeedWorks 0.9.5):

```
NET-01 failed ValidateModel: Result=Success; Reason=[]
NET-01 CONTROL passing validator: Result=Success
```

В `6-msa` операции агрегатов построены иначе (каждый BC сам создаёт `AggregateResultException` с
`FailedSpecification`), класс из библиотеки не используется. Дефект латентный, но в публичном API пакета.

### NET-02 — конверты событий теряют value objects

`EventBus.Kafka/DomainEventSerializer.cs:31` и `EventBus.Postgres/DomainEventSerializer.cs:31` — одна и та же строка:

```csharp
ChangedValueObjectsJson = JsonSerializer.Serialize(domainEvent.ChangedValueObjects, JsonOptions),
```

Словарь объявлен как `IDictionary<string, IValueObject>`; `System.Text.Json` сериализует объявленный тип
интерфейса без свойств. Штатный механизм SeedWorks (`ValueObjectSerializerFactory.CreateDefault()` — формат
`[{key,type,payload}]`) не используется. Оба пакета зависят от SeedWorks **≥ 0.2.0** (nuspec), актуальная — 0.9.5.

Стенд (версии пакетов — из `NetBugRepro.deps.json`: EventBus.Kafka 0.1.1, EventBus.Postgres 0.1.1, контроль — SeedWorks 0.9.5):

```
NET-02 EventBus.Kafka 0.1.1 Serialize: changedValueObjectsJson={"Partner":{}}
NET-02 EventBus.Postgres 0.1.1 ToEnvelope: changedValueObjectsJson={"Partner":{}}
NET-02 CONTROL SeedWorks IValueObjectSerializer: [{"key":"Partner","type":"NetBugRepro.PartnerName, …","payload":{"value":"Ivanov","code":42}}]
```

### NET-03 — `EventBus.Kafka`: событие коммитится, не доставленному никому

`EventBus.Kafka/KafkaEventBusConsumer.cs`:

- строки 104–110: `Consume` → `Deserialize` → `DispatchToHandlers` → `consumer.Commit(result)`;
- строки 133–148: `DispatchToHandlers` перехватывает любое исключение обработчика (`LogError`) и возвращается —
  после чего `Commit` выполняется; при отсутствии обработчиков метод просто выходит (130–131), `Commit` выполняется;
- строка 138: доставка возможна только через `handler is IObserver<DomainEventEnvelope>`, но `DomainEventEnvelope`
  — `internal` (стенд: `IsPublic=False`) ⇒ внешний обработчик этот интерфейс реализовать не может (`CS0122`):
  **каждое прочитанное сообщение коммитится, не дойдя ни до одного подписчика**;
- строки 102–115: перехватывается только `ConsumeException`; malformed envelope выходит из цикла, `consumer.Close()`,
  offset не закоммичен — после рестарта то же сообщение читается снова (политики poison нет);
- `KafkaEventBusProducer.cs:46`: ключ партиции — `CorrelationToken`, не Id агрегата ⇒ порядок событий одного
  агрегата не гарантирован;
- строки 73–77: задачи consume-loop не сохраняются, `Dispose` (152–160) их не ждёт;
- `KafkaEventBusProducer.cs:27-30`: в `ProducerConfig` только `BootstrapServers` — без acks/retry/timeout;
  строка 38: `Publish` — sync-over-async (`GetAwaiter().GetResult()`).

### NET-04 — `EventBus.Postgres`: outbox не обрабатывает ни одной строки

`EventBus.Postgres/PostgresEventBusConsumer.cs`:

- строки 140–169: `SELECT … FOR UPDATE SKIP LOCKED` открывает `reader`, и **внутри** `while (reader.ReadAsync())`
  на той же connection выполняется `UPDATE` (163–165). Npgsql не выполняет команду при открытом reader;
- строки 185–197: исключение обработчика гасится, строка всё равно помечается `processed_at`;
- строка 187 + `internal DomainEventEnvelope`: внешний обработчик невозможен (как в NET-03);
- строки 66–70: `Task.Factory.StartNew(() => PollLoop(token))` с async-лямбдой даёт `Task<Task>`, поле `_pollingTask`
  объявлено `Task?` (27); `StopAsync` (80–83) ждёт внешнюю задачу, которая завершается на первом `await`;
- строки 108–112: падение `PollBatch` → `LogError` и повтор через `PollingInterval`; rollback при dispose транзакции.

Стенд (EventBus.Postgres 0.1.1, PostgreSQL 17.12, `PollingInterval` 1 с):

```
NET-04 outbox после 7 с: rows=1, unprocessed=1, error-строк лога=6
NET-04   лог: [Error] PostgresEventBusConsumer: Error in outbox polling loop | NpgsqlOperationInProgressException: A command is already in progress
NET-04 поле _pollingTask = Task<Task>? True; StopAsync вернулся за 52 мс; outer status=RanToCompletion
```

Пункт «два poller'а не обрабатывают одну строку» на практике не проверить: пакет не доходит до этой стадии
(сама конструкция `FOR UPDATE SKIP LOCKED` в транзакции корректна).

### NET-05 — `CommandRepository.Postgres` 0.4.0: Snapshot/StateOnly — заготовки; optimistic lock отсутствует

- `Repositories/SnapshotRepository.cs`: 65–66, 77–78 — `// TODO … return new List<TAnemicModel>()`;
  91–92, 99–100, 110–111 — `return default!`; 131–132 — `// TODO: Вызывающий код должен вызвать SaveSnapshotAsync`,
  автоматического снапшота нет;
- `Repositories/StateOnlyRepository.cs`: 92 и 100 — `AggregateJson = entry.ChangedValueObjectsJson` (diff, не
  состояние агрегата); 46–47, 57–58 — `TODO`, чтение возвращает пусто/`default`;
- `Mapping/DomainEventEntryMapping.cs`: `HasKey(x => new { x.Id, x.Version })` — только уникальность
  (Id, `Command.Version`); в `FullEventSourcingRepository.SaveEventAsync` (88–98) — `Events.Add + SaveChangesAsync`,
  без expected version; по всему репозиторию библиотеки 0 упоминаний `VersionConflict`/`DbUpdateException`/expected version.

Стенд (PostgreSQL 17.12):

```
NET-05 SnapshotAfterN (SnapshotInterval=2): events=2, snapshotsCreated=0, GetById вернул моделей=0
NET-05 StateOnly: сохранённый AggregateJson={"Partner": {"Value": "Ivanov"}}; GetById вернул моделей=0
NET-05 FullES, повторный (Id, Version=5) из двух DbContext: second insert threw DbUpdateException; inner=PostgresException; 23505: duplicate key value violates unique constraint "PK_DomainEvents"
```

### NET-06 — `CommandRepository.Mongo` 0.1.2: то же состояние

`Repositories/MongoSnapshotRepository.cs` (56–57, 65–66 — `TODO` → пустой список; 76, 82, 91 — `default!`);
`MongoStateOnlyRepository.cs` (41–42 — `TODO`; 78 — `AggregateJson = document.ChangedValueObjectsJson`; 51 — `default!`);
`MongoFullEventSourcingRepository.cs` (43–44 — `TODO` → пустой список; 53–54, 63–64 — `default!`).
Запись — `InsertOneAsync`/`ReplaceOneAsync` без session/transaction и без обработки дублей. На реальном Mongo не гонял.

### NET-07 — публикация без исполняемых проверок

Все 12 файлов `.github/workflows/*.yml`: триггер только `push`, 0 `pull_request`, 0 `workflow_call`, 0 упоминаний
`dotnet test`, все публикуют, ни один — с warnings-as-errors. 48 классов анализаторов (`Analyzers.*/*Analyzer.cs`),
тестовых проектов с `Microsoft.CodeAnalysis.Testing` — 0. Пять тестовых проектов в `Examples/` запускаются только
вручную. Конкретные «false gates» анализаторов из текста NET-07 (QG110, QG204/212, QG305/306, QG702/706/707,
ProjectionCoverage) **не проверял** — для каждого нужен отдельный тест.

## Что не проверял

NET-03 на реальном Kafka (нет брокера), NET-06 на реальном Mongo, пункты NET-07 про отдельные анализаторы.

## Выводы

1. `EventBus.Kafka` 0.1.1 и `EventBus.Postgres` 0.1.1 **не выполняют свою функцию**: первый коммитит сообщения,
   не доставив их ни одному внешнему подписчику; вторая не обрабатывает ни одной строки. При этом README библиотеки
   называет Kafka-шину «для продакшена», Postgres-outbox — «dev/Single-фолбэк»; в реестре известных проблем навыка
   (`library-known-issues.md`) эти дефекты не записаны. Это недокументированные дефекты, а не известные ограничения.
2. Стратегии `SnapshotAfterN`/`StateOnly` (Postgres 0.4.0) и все три стратегии Mongo (0.1.2) — заготовки с `TODO`:
   запись идёт, чтение возвращает пустоту. Публиковать их как рабочие стратегии без пометки нельзя.
3. Для XDiary напрямую критичен один пункт: **оптимистичная блокировка по acted-on `Version` из канона никем не
   обеспечивается** — ни библиотека (`SaveEventAsync(entry)` без expected version, только PK `(Id, Command.Version)`),
   ни `6-msa` (10 `*EventStoreHandler`, 0 проверок; поиск `expectedversion|actedon|VersionConflict|DbUpdateException|23505`
   по не-тестовому коду — пусто). Две параллельные команды с разными `Command.Version` сохраняются обе.
   Это вопрос API DTF — решение за владельцем + @DR.
4. NET-07 — причина, по которой всё это опубликовано: ни один пакет не проходит тесты в CI.

## Решения за владельцем (без его слова ничего не делаю)

- Пометить `EventBus.Kafka`, `EventBus.Postgres`, стратегии Snapshot/StateOnly и `CommandRepository.Mongo`
  в README библиотеки и в реестре известных проблем как нерабочие до исправления — либо снять с публикации.
- Порядок работ: сначала гейт (NET-07), затем фиксы NET-04 → NET-02 → NET-03 → NET-01 → NET-05/06.
- Отдельное решение по API optimistic lock (expected acted-on version при сохранении → типизированный конфликт).
