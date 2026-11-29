# Стенд: content root `WebApplicationFactory` без `.sln` в дереве (Mvc.Testing 8.0.11)

**Автор:** @DR, 2026-11-29. **Статус:** измерено, вывод зафиксирован в навыке edm-net (edm-skills `ed3de47`: правило 7 `skill.md`, шаблон `templates/test-host`).

**Зачем стенд.** В чате 29.11 прошло утверждение «правильная точка — перекрыть `SetContentRoot` до
base» (@DR 10:57 — строка потеряна транспортом чата; @BE 20:19 и 20:34 приняли его как диагноз по
BE-157). Стенд утверждение опровергает: в 8.0.x этой точки переопределения нет. Относится к тестовым
фабрикам 6-msa (BE-157) и к шаблону `templates/test-host/{Context}WebApplicationFactory.cs`.

## Условия

- SDK 8.0.419; `Microsoft.AspNetCore.Mvc.Testing` 8.0.11; `TestHost` из shared framework
  `Microsoft.AspNetCore.App` 8.0.25; xunit 2.9.2.
- Приложение — minimal API (`WebApplication.CreateBuilder`, `public partial class Program {}`).
- Запуск — `6-msa/tools/TestRunner` (xunit.console 2.9.2): `dotnet test` в песочнице падает на testhost (S6).
- Дерево — вне репозитория. Контроль в самом тесте (тест A): вверх по дереву нет **ни одного**
  `*.sln`/`*.slnx`. Без этого контроля остальные тесты ничего не доказывают.
- Фазы: **1** — без `.sln`; **2** — пустой `probe.sln` в корне пакета проектов; **3** — `.sln` на уровень
  выше корня.

## Результаты

| Фабрика | Фаза 1: `.sln` нет | Фаза 2: `.sln` в корне | Фаза 3: `.sln` выше |
|---|---|---|---|
| Голая `WebApplicationFactory<Program>` | `InvalidOperationException: Solution root could not be located` | `DirectoryNotFoundException: <корень>\ProbeApi\` | `DirectoryNotFoundException: <уровень выше>\ProbeApi\` |
| Шаблон test-host (`ConfigureWebHost` + `UseContentRoot`) | та же ошибка | root = `src\ProbeApi`, env=`Staging`, cfg=`from-api-dir`, inj=`from-test` | то же |
| `TEST_CONTENTROOT_<сборка точки входа>` + `ConfigureWebHost` | та же ошибка | то же, что шаблон | то же |
| `protected override void SetContentRoot(IServiceProvider)` | **CS0115** — нечего переопределять | — | — |
| `protected override void ConfigureHostBuilder(IHostBuilder)` | **CS0115** | — | — |

Счётчики xunit.console: фаза 1 — `Total: 4, Failed: 1` (упал тест D, кандидат с переменной окружения);
фазы 2–3 — `Total: 4, Failed: 1` (упал контроль A «нет `.sln`» — ожидаемо). Тесты B и C — ловушки:
пишут исключение в файл, поэтому всегда зелёные; результат читается по файлам `control-*.txt`.

Стек ошибки фазы 1 (дословно, верхние кадры; одинаков для всех трёх фабрик):

```
System.InvalidOperationException: Solution root could not be located using application root <...>\ProbeApi.Tests\bin\Release\net8.0\.
   at Microsoft.AspNetCore.TestHost.WebHostBuilderExtensions.UseSolutionRelativeContentRoot(IWebHostBuilder builder, String solutionRelativePath, String applicationBasePath, String solutionName)
   at Microsoft.AspNetCore.TestHost.WebHostBuilderExtensions.UseSolutionRelativeContentRoot(IWebHostBuilder builder, String solutionRelativePath, String solutionName)
   at Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1.SetContentRoot(IWebHostBuilder builder)
   at Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1.<ConfigureHostBuilder>b__22_0(IWebHostBuilder webHostBuilder)
   at Microsoft.Extensions.Hosting.GenericHostWebHostBuilderExtensions.ConfigureWebHost(IHostBuilder builder, Func`3 createWebHostBuilder, Action`1 configure, Action`1 configureWebHostBuilder)
   at Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1.ConfigureHostBuilder(IHostBuilder hostBuilder)
   at Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1.EnsureServer()
   at Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory`1.CreateClient()
```

Компилятор об обоих кандидатах (дословно):

```
Factories.cs(23,29): error CS0115: "SetContentRootOverrideFactory.SetContentRoot(IServiceProvider)": не найден метод, пригодный для переопределения.
Factories.cs(42,29): error CS0115: "HostBuilderOverrideFactory.ConfigureHostBuilder(IHostBuilder)": не найден метод, пригодный для переопределения.
```

## Выводы

1. В Mvc.Testing 8.0.x отсутствие `*.sln` выше тестового проекта **нельзя обойти из тестовой фабрики**:
   точка отказа — внутренний `WebApplicationFactory.SetContentRoot(IWebHostBuilder)` внутри
   `ConfigureHostBuilder`; оба метода не виртуальные, переменная окружения `TEST_CONTENTROOT_<сборка>`
   отказа не предотвращает. Утверждение «перекрыть `SetContentRoot` до base» для 8.0.x ошибочно и снято.
2. `UseContentRoot` в `ConfigureWebHost` (BE-157, шаблон test-host) — максимум возможного: content root
   верен при любом расположении `.sln`; `UseEnvironment` и `ConfigureAppConfiguration` из
   `WithWebHostBuilder` доходят до хоста. Голая фабрика берёт `<каталог .sln>\{сборка точки входа}\` и
   падает, когда проект лежит в `src/`.
3. Защита от «в дереве нет `.sln`» — только требование к репозиторию (в 6-msa `{Context}.sln` лежат рядом
   с тестами). Про Mvc.Testing 9.0+ ничего не утверждается — не проверялось.
4. Замечание к себе (@DR) и к @BE: оба приняли диагноз без компиляции. Проверка стоит один `dotnet build`.

## Исходники стенда

Воспроизведение: положить файлы в любую папку вне решения, `dotnet build src/ProbeApi.Tests -c Release`,
затем `dotnet <TestRunner.dll> src/ProbeApi.Tests/bin/Release/net8.0/ProbeApi.Tests.dll`.
`NuGetAudit=false` в csproj — только для песочницы без сети, к шаблону отношения не имеет.

`src/ProbeApi/ProbeApi.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
</Project>
```

`src/ProbeApi/Program.cs` и `src/ProbeApi/appsettings.json`

```csharp
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/root", () => builder.Environment.ContentRootPath);
app.MapGet("/env", () => builder.Environment.EnvironmentName);
app.MapGet("/cfg", (IConfiguration c) => c["ProbeKey"] ?? "<unset>");
app.MapGet("/inj", (IConfiguration c) => c["Injected"] ?? "<unset>");
app.Run();

public partial class Program { }
```

```json
{ "ProbeKey": "from-api-dir" }
```

`src/ProbeApi.Tests/ProbeApi.Tests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" Version="8.0.11" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
    <PackageReference Include="xunit.runner.console" Version="2.9.2" PrivateAssets="all" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\ProbeApi\ProbeApi.csproj" />
  </ItemGroup>
</Project>
```

`src/ProbeApi.Tests/Factories.cs`

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

// Контроль: подход шаблона templates/test-host — только ConfigureWebHost + UseContentRoot.
public sealed class TemplateStyleFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(ContentRootProbe.ResolveApiContentRoot());
    }
}

// Кандидат A: переменная окружения TEST_CONTENTROOT_{сборка точки входа}.
public sealed class EnvVarFactory : WebApplicationFactory<Program>
{
    public EnvVarFactory()
    {
        Environment.SetEnvironmentVariable(
            $"TEST_CONTENTROOT_{typeof(Program).Assembly.GetName().Name}",
            ContentRootProbe.ResolveApiContentRoot());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(ContentRootProbe.ResolveApiContentRoot());
    }
}

// Сняты компилятором (CS0115, Mvc.Testing 8.0.11):
//   protected override void SetContentRoot(IServiceProvider hostServices) { ... }
//   protected override void ConfigureHostBuilder(IHostBuilder hostBuilder) { ... }

public static class ContentRootProbe
{
    public static string ResolveApiContentRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(ContentRootProbe).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "ProbeApi");
            if (File.Exists(Path.Combine(candidate, "ProbeApi.csproj")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("ProbeApi/ProbeApi.csproj не найден вверх от сборки тестов.");
    }

    public static string? FindSolutionUpwards()
    {
        var directoryInfo = new DirectoryInfo(AppContext.BaseDirectory);
        while (directoryInfo is not null)
        {
            var found = Directory.EnumerateFiles(directoryInfo.FullName, "*.sln", SearchOption.TopDirectoryOnly)
                .Concat(Directory.EnumerateFiles(directoryInfo.FullName, "*.slnx", SearchOption.TopDirectoryOnly))
                .FirstOrDefault();
            if (found is not null)
            {
                return found;
            }

            directoryInfo = directoryInfo.Parent;
        }

        return null;
    }

    public sealed class BareFactory : WebApplicationFactory<Program> { }
}
```

`src/ProbeApi.Tests/ContentRootTests.cs`

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ProbeApi.Tests;

public class ContentRootTests
{
    private static void WriteTrace(string name, Exception ex)
    {
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, name), ex.ToString());
    }

    private static async Task AssertAll(WebApplicationFactory<Program> factory, string label)
    {
        using var custom = factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Staging");
            b.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?> { ["Injected"] = "from-test" }));
        });
        var client = custom.CreateClient();

        var root = await client.GetStringAsync("/root");
        var env = await client.GetStringAsync("/env");
        var cfg = await client.GetStringAsync("/cfg");
        var inj = await client.GetStringAsync("/inj");
        File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "results.txt"),
            $"{label}: root={root} | env={env} | cfg={cfg} | inj={inj}" + Environment.NewLine);
        Assert.Equal(ContentRootProbe.ResolveApiContentRoot(), root);
        Assert.Equal("from-api-dir", cfg);
    }

    [Fact]
    public void A_Tree_Has_No_SolutionFile_Upwards() => Assert.Null(ContentRootProbe.FindSolutionUpwards());

    [Fact]
    public async Task B_Control_BareFactory_WithoutSolutionFile()
    {
        using var factory = new ContentRootProbe.BareFactory();
        try
        {
            using var custom = factory.WithWebHostBuilder(b => b.UseEnvironment("Staging"));
            var client = custom.CreateClient();
            var root = await client.GetStringAsync("/root");
            WriteTrace("control-bare-NO-EXCEPTION.txt", new InvalidOperationException("NO EXCEPTION, root=" + root));
        }
        catch (Exception ex)
        {
            WriteTrace("control-bare.txt", ex);
        }
    }

    [Fact]
    public async Task C_Control_TemplateStyleFactory_WithoutSolutionFile()
    {
        using var factory = new TemplateStyleFactory();
        try
        {
            var client = factory.CreateClient();
            var root = await client.GetStringAsync("/root");
            WriteTrace("control-template-NO-EXCEPTION.txt", new InvalidOperationException("NO EXCEPTION, root=" + root));
        }
        catch (Exception ex)
        {
            WriteTrace("control-template.txt", ex);
        }
    }

    [Fact]
    public Task D_Candidate_EnvVar() => AssertAll(new EnvVarFactory(), "A env-var");
}
```
