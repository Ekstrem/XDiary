# Стенд: проверка подозрений NET-01…NET-05 на опубликованных пакетах DigiTFactory.Libraries

Отчёт с результатами — `../2026-12-01-net-bugs-verification.md`. Стенд только измеряет, ничего в библиотеке не правит.

## Что здесь

- `NetBugRepro.csproj` — xunit 2.9.2; ссылки на **опубликованные** пакеты:
  `DigiTFactory.Libraries.SeedWorks` 0.9.5, `EventBus.Kafka` 0.1.1, `EventBus.Postgres` 0.1.1,
  `CommandRepository.Postgres` 0.4.0 (+ Npgsql/EF 8.0.x, Confluent.Kafka 2.6.1 — транзитивно).
- `Probe.cs` — минимальный контекст `IProbe`, модель, VO `PartnerName`, событие, логгер в файл.
- `Net01_02_03_Tests.cs` — NET-01 (в памяти), NET-02 (сериализаторы пакетов через reflection — они internal),
  NET-03/04 (доступность `DomainEventEnvelope`).
- `PostgresTests.cs` — NET-04 (outbox на реальном PostgreSQL), NET-05 (стратегии хранилища на реальном PostgreSQL).

## Как запустить

1. Локальный PostgreSQL 17 (одноразовый кластер, trust, только 127.0.0.1):

   ```
   initdb -D pgdata -U postgres -A trust -E UTF8 --locale=C
   pg_ctl -D pgdata -o "-p 55432 -c listen_addresses=127.0.0.1" -l pg.log -w start
   ```

   Из PowerShell запускайте `pg_ctl start` через `cmd /c "… < NUL > start.log 2>&1"`: иначе консоль ждёт
   канал, унаследованный процессом `postgres`, и команда не возвращается.

2. Сборка и прогон настоящим `xunit.console` (`dotnet test` в песочнице падает на testhost, S6):

   ```
   dotnet build -c Release
   set PROBE_PG=1
   dotnet <TestRunner.dll> bin\Release\net8.0\NetBugRepro.dll
   ```

   `TestRunner` — `6-msa/tools/TestRunner` (обёртка над xunit.console.dll из кэша NuGet).

3. Остановить: `pg_ctl -D pgdata -m fast -w stop` (той же обёрткой `cmd /c`).

## Как читать результат

12 тестов. Девять формулируют **ожидаемое по контракту** поведение и падают, пока дефект не исправлен;
три — контрольные (проходящий валидатор → Success; штатный `IValueObjectSerializer` сохраняет payload;
рекордер типа исключения при дубле версии). Фактические значения пишутся в `bin/Release/net8.0/results.txt`,
лог outbox-консьюмера — в `outbox.log` рядом со сборкой.
