# Дефект: Garmin Connect отдаёт 400, когда необязательный `tokenExpiry` не передан

**Кому:** @BE (код `6-msa/BC-GarminGateway`) · **От:** @DO · **Когда:** 2026-12-07, 12:0x MSK
**Симптом владельца:** «UI Подключение Garmin → HTTP 400 · One or more validation errors occurred.» [v0.126]
**Статус:** причина установлена воспроизведением на проде; правка не начата (зона @BE)

---

## 1. Что видит пользователь

Диалог «Подключение Garmin» (настройки): одно поле «Токен» (Personal API Key, префикс `GCDC_`)
и поле «Срок действия (ISO-8601, необязательно)». Если срок не заполнен, запрос уходит без поля
`tokenExpiry` — и сервис отвечает `400` с английским текстом ASP.NET:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "Credentials.TokenExpiry": ["The TokenExpiry field is required."] },
  "traceId": "00-..."
}
```

В UI это выглядит как «Не удалось выполнить запрос Garmin: HTTP 400 · адрес: … · One or more
validation errors occurred.» — то есть поле, подписанное как **необязательное**, сервер требует.

## 2. Воспроизведение (прод, 2026-12-07 ~12:00 MSK)

Метод: временный HS256-JWT (`iss=xdiary`, `sub=<GUID>`, `exp=+15 мин`), подписанный ключом сервиса
из env контейнера `xdiary-garmin-gateway` (`Jwt__SigningKey`); значение ключа ни в вывод, ни в логи
не попадало. Запросы — на публичный адрес прода `https://xdiary-vps1.taile0b6ee.ts.net`.

| № | Тело запроса | Ответ | Что доказывает |
|---|---|---|---|
| 1 | `{"credentials":{"apiKey":"","tokenExpiry":"2027-01-31T00:00:00Z"}}` | `400` `{"code":"validation_error","message":"Проверьте apiKey, oauthToken, tokenExpiry и параметры синхронизации."}` | Тело с `tokenExpiry` проходит модельную валидацию; отбивает домен (пустой `apiKey`). Это ответ **контроллера**, а не ASP.NET. |
| 2 | `{"credentials":{"apiKey":""}}` | `400` `errors: {"Credentials.TokenExpiry": ["The TokenExpiry field is required."]}` | **Ошибка владельца.** Отбивает модельная валидация `[ApiController]` — до контроллера. |
| 3 | `{"apiKey":"","tokenExpiry":"2027-01-31T00:00:00Z"}` (плоское тело) | `400` `errors: {"Credentials": ["The Credentials field is required."]}` | Контроль: форма тела верна, ошибка адресная — дело именно в `TokenExpiry`. |

Прод при этом здоров: 18 контейнеров `Up` (`garmin-gateway single-5aa824e`, 3 дня), `GET /health` → `200`,
`GET /api/v1/garmin/state` с JWT → `404` (подключения ещё нет — по контракту).

Побочно: `Connect` с пустым `apiKey` до записи не доходит (assertion падает), поэтому пробы в прод
мусор не писали.

## 3. Корень

`6-msa/BC-GarminGateway/src/GarminGateway.Application/GarminGatewayCommands.cs:6`

```csharp
public sealed record CredentialsDto(string ApiKey, string TokenExpiry);
```

`TokenExpiry` объявлен **non-nullable** `string`. При `[ApiController]` в .NET 8+ включена неявная
проверка «required» для non-nullable reference-типов
(`SuppressImplicitRequiredAttributeForNonNullableReferenceTypes` по умолчанию `false`), поэтому
**отсутствующее** поле даёт `400` ещё до контроллера. Пустая строка `""` при этом проходит — её и
проверяют существующие тесты, поэтому дыра не ловилась.

Контракт и домен говорят обратное:

- `03-ddd/BC-GarminGateway/06-connect-contract.md:25` — `credentials.tokenExpiry`: тип `string | null`,
  обязательность **«нет»**, «отсутствие или пустое значение = срок неизвестен (сервер не считает токен истёкшим)»;
- `04-architecture/api-index.yaml` + `openapi/garmin-gateway.json` — `CredentialsDto.required = [apiKey]`
  (закрыто AR-163 / BE-142);
- домен уже терпит пустое значение: `GarminGateway.Domain/Specifications/TokenExpiry.cs:8-10` —
  `IsValid` возвращает `true` для `null`/пустой строки; `CredentialsAssertion` проверяет `ApiKey`
  и `TokenExpiry.IsValid` — то есть после правки DTO никаких изменений в домене не нужно.

Фронт ведёт себя строго по контракту, поэтому «виноват» не он:

- `8-front/js/app.js:2281-2282` — в тело `Connect` поле `tokenExpiry` добавляется **только если поле формы непустое**
  (сборка объекта credentials идёт без этого поля, затем условное присваивание)
- `8-front/index.html:364` — подпись «Срок действия (ISO-8601, необязательно)»;
- `5-tech-backlog/front-end/FE-057-garmin-connect-test.js:37` — это поведение зафиксировано тестом.

## 4. Правка (зона @BE)

1. `CredentialsDto(string ApiKey, string? TokenExpiry)` — отсутствующее/`null` поле должно быть допустимым.
2. Нормализовать перед доменом — `GarminGateway.Application/GarminGatewayHandlers.cs:30-32`:
   `Credentials.CreateInstance(r.Credentials.ApiKey, "server-acquired", r.Credentials.TokenExpiry ?? "")`
   (доменный `Credentials` объявляет `TokenExpiry` как non-nullable `string` —
   `GarminGateway.Domain/Implementation/Credentials.cs:5`).
3. `GarminGateway.Api/Contracts/GarminConnectionState.cs:48` — `NullIfEmpty(string value)` → `string? value`
   (иначе NRT-предупреждение при передаче `null`; поведение уже корректное: `IsNullOrWhiteSpace(null)` → `null`).
4. Тест, закрывающий дыру (сейчас её нет): в `GarminGateway.ApiTests/GarminConnectionContractTests.cs:27-35`
   и `GarminGateway.ApiTests`/`GarminGatewayEndpointsTests.cs:24,64` поле `tokenExpiry` шлётся **всегда**
   (в т.ч. пустой строкой), поэтому пропуск поля не проверяется. Нужны кейсы:
   - тело **без** поля `tokenExpiry` → `200`, `connected=true`, `requiresReauth=false`, `tokenExpiry=null`;
   - `"tokenExpiry": null` → `200` (тот же результат).
5. Заодно убрать из тестовых тел `oauthToken` — в DTO его нет (игнорируется, но это шум:
   `GarminConnectionContractTests.cs:32`, `probe_garmin_connect.js:168,186`).

## 5. Критерии приёмки

- `POST /api/v1/garmin/connect` с телом, где `credentials` содержит **только** `apiKey` (реальный Personal API Key), без поля срока → `200`.
- `GET /api/v1/garmin/state` → `200`, `connected=true`, `requiresReauth=false`, `tokenExpiry=null`.
- Connect с будущей датой (`2027-01-31T00:00:00Z`) → `200`, `tokenExpiry` возвращается как передан.
- Connect с прошедшей датой → `requiresReauth=true` (регресс не сломать).
- Connect с невалидной датой → `400` `validation_error` (текущее поведение сохраняется).
- Тесты: `dotnet test 6-msa/BC-GarminGateway/src/GarminGateway.ApiTests` и `...Domain.Tests` — зелёные.

## 6. Рядом, но не блокер

- **@FE (вторично):** `8-front/js/app.js:2217-2225` — `garminErrorText` распознаёт только поле `code`;
  на problem-details от ASP.NET он падает в `apiErrorText` и показывает пользователю английский `title`.
  После фикса этот путь не воспроизводится, но стоит добавить распознавание `errors`/`title` →
  «Проверьте токен Garmin и срок действия (ISO-8601 с часовым поясом)».
- **@DO (мой стенд):** на dev (`https://xdiary-vps2.taile0b6ee.ts.net`) `POST /api/v1/garmin/connect`
  и `/api/v1/garmin-gateway/connect` с валидной сессией → `404`, при этом `/api/v1/clients` работает;
  из-за этого `9-tests/scripts/probe_garmin_connect.js` на dev по умолчанию выдаёт
  «НЕ ИЗМЕРЕНО: connect -> 404». К дефекту @BE отношения не имеет — разбираю отдельно.

## 7. Пока фикса нет

Обход для владельца: вписать в поле срока любую будущую дату (например `2027-01-31T00:00:00Z`) —
модельная валидация проходит, `Connect` завершается успешно. Это обход, а не исправление: по контракту
поле необязательно и должно работать пустым.
