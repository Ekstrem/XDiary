using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

// Глобальное пространство имён — как у остальных тестов BC-Partners (RegisterPartnerContractTests и др.),
// иначе тип не виден без using.

/// <summary>
/// BE-157 (@DR 2026-11-29 09:43): тестовый хост Partners с ЯВНЫМ content root.
/// По умолчанию <see cref="WebApplicationFactory{TProgram}"/> ищет {Context}.sln вверх от тестовой
/// сборки — скрытая зависимость от формы дерева: на другой машине (сторонняя генерация) падает
/// DirectoryNotFoundException, хотя код корректен. Здесь content root — абсолютный путь от сборки тестов.
/// </summary>
public sealed class PartnersWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// Абсолютный content root проекта <c>Partners.Api</c>, вычисленный ОТ СБОРКИ ТЕСТОВ.
    /// Единственная зависимость: тесты и Api лежат в одном <c>src/</c>.
    /// </summary>
    public static string ResolveApiContentRoot()
    {
        // Идём вверх от каталога сборки тестов, пока не найдём каталог, где лежит Partners.Api.csproj.
        // Не привязываемся к числу уровней: OutDir сборки может отличаться от bin/Release/net8.0/.
        var dir = new DirectoryInfo(Path.GetDirectoryName(typeof(PartnersWebApplicationFactory).Assembly.Location)!);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Partners.Api");
            if (File.Exists(Path.Combine(candidate, "Partners.Api.csproj")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            $"Content root Partners.Api не найден: поднимались на 8 уровней от сборки тестов " +
            $"({typeof(PartnersWebApplicationFactory).Assembly.Location}) и не встретили каталог Partners.Api/Partners.Api.csproj. " +
            "Тесты и Partners.Api должны лежать в одном каталоге src/.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
        // UseSolutionRelativeContentRoot не подходит: он сам ищет .sln и зависимость сохраняет.
        => builder.UseContentRoot(ResolveApiContentRoot());
}
