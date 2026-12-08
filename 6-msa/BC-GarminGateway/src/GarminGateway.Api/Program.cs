using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using GarminGateway.Api;
using GarminGateway.Api.HealthChecks;
using GarminGateway.Api.Clients;
using GarminGateway.Application;
using GarminGateway.Application.Garmin;
using DigiTFactory.Libraries.CrossCutting.Resilience;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.DomainServices;
using GarminGateway.InternalContracts;
using GarminGateway.Storage;
using DigiTFactory.Libraries.CommandRepository.Postgres.Extensions;
using DigiTFactory.Libraries.CommandRepository.Postgres.Repositories;
using DigiTFactory.Libraries.EventBus.InMemory.Extensions;
using DigiTFactory.Libraries.ReadRepository.Postgres.Extensions;
using XDiary.Contracts;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(c => c.RegisterModule<RegisterDependencies>());
builder.Services.AddAuthorization(o => o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<GarminGateway.Application.Commands.ConnectCommand>());
builder.Services.AddEventStorePostgres<IGarminGateway, IGarminGatewayAnemicModel>(
    builder.Configuration.GetConnectionString("CommandDb") ?? "",
    configureOptions: null,
    configureNpgsql: npgsql => npgsql.MigrationsAssembly("GarminGateway.Storage").EnableRetryOnFailure());
builder.Services.AddScoped<IEventStoreRepository<IGarminGateway, IGarminGatewayAnemicModel>, GarminGatewayEventSourcingRepository>();
builder.Services.AddScoped<DigiTFactory.Libraries.SeedWorks.TacticalPatterns.IAnemicModelRepository<IGarminGateway, IGarminGatewayAnemicModel>, GarminGatewayEventSourcingRepository>();
builder.Services.AddScoped<GarminGatewayEventReplay>();
builder.Services.AddScoped<DigiTFactory.Libraries.CommandRepository.Postgres.Repositories.IEventProjector, GarminGateway.Api.Events.GarminGatewayEventProjector>();
builder.Services.AddScoped<DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository.IRebuildService<IGarminGateway>, DigiTFactory.Libraries.CommandRepository.Postgres.Repositories.EventStoreRebuildService<IGarminGateway>>();
// BE-149 (CommandRepository.Postgres 0.3.0): доменный rehydrator Full ES — без него DI падает явно.
builder.Services.AddScoped<IEventStreamRehydrator<IGarminGateway, IGarminGatewayAnemicModel>, GarminGatewayEventRehydrator>();
builder.Services.AddEventBusInMemory();
builder.Services.AddReadStorePostgres<IGarminGateway, GarminSyncReadModel, ReadDbContext>(builder.Configuration.GetConnectionString("ReadDb") ?? "", null);
builder.Services.AddReadStorePostgres<IGarminGateway, GarminSyncJobReadModel, ReadDbContext>(builder.Configuration.GetConnectionString("ReadDb") ?? "", null);
builder.Services.AddReadStorePostgres<IGarminGateway, GarminActivityReadModel, ReadDbContext>(builder.Configuration.GetConnectionString("ReadDb") ?? "", null);
builder.Services.AddScoped<IGarminActivityStore, GarminActivityStore>();
builder.Services.AddScoped<IGarminSyncJobStore, GarminSyncJobStore>();
// BE-133: DbContextOptions ПОСЛЕ store-регистраций (порядок как в Journal) — иначе Autofac падает.
builder.Services.AddSingleton<Microsoft.EntityFrameworkCore.DbContextOptions>(sp => sp.GetRequiredService<Microsoft.EntityFrameworkCore.DbContextOptions<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>>());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IActorProvider, HttpActorProvider>();

// BE-178 шаг 2: клиент Garmin Personal API. Только через AddResilientHttpClient (DTF CrossCutting) —
// «единственный разрешённый способ создавать HttpClient» (QG-611): retry+jitter для транспортных сбоёв,
// circuit breaker, timeout. Обработку 429/Retry-After от Garmin Polly не делает (ResiliencePolicies ретраит
// только исключения транспорта) — она внутри клиента. Политика ретраев не должна повторять 429:
// это добило бы токен, ради защиты которого сделан троттлинг.
builder.Services.AddResilientHttpClient<IGarminPersonalApiClient, GarminPersonalApiClient>(retryCount: 2)
    .ConfigureHttpClient(c => c.BaseAddress = new Uri(GarminPersonalApiClient.DefaultBaseUrl));
// BE-178 шаг 4: query-time imported через Journal internal API, сервисный JWT sub=garmin-gateway.
builder.Services.AddResilientHttpClient<IGarminJournalImportReader, JournalImportReader>(retryCount: 2)
    .ConfigureHttpClient(c => c.BaseAddress = new Uri(builder.Configuration["Services:Journal"] ?? "http://journal:8080"));
// BE-140: без консьюмера/хендлера проекции garmin_sync_read остаётся пустой (класс BE-134/BE-138).
builder.Services.AddHostedService<GarminGateway.Api.Events.GarminGatewayEventConsumer>();
builder.Services.AddSingleton<GarminGateway.Api.Events.GarminGatewayEventHandler>();
builder.Services.AddSingleton<GarminGateway.Api.Events.GarminGatewayEventStoreHandler>();
// BE-178 шаг 3: фоновые SyncJob; durable-решения через агрегат, reference data напрямую в read-store.
builder.Services.AddHostedService<SyncJobRunner>();



builder.Services.AddHealthChecks().AddCheck<DbHealthCheck>("postgres");
System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
    {
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "xdiary",
        ValidateIssuer = true,
        ValidateAudience = false,
        ValidateLifetime = true,
        IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(XDiary.Contracts.JwtSigningKey.Resolve(builder.Configuration["Jwt:SigningKey"], builder.Environment.IsDevelopment()))
    });
// ADR-037 (BE-164): метрики OpenTelemetry → /metrics (Prometheus), одна регистрация на BC; service_name = имя сервиса в lock.
builder.Services.AddXdiaryMetrics("garmin-gateway", XDiary.Contracts.Versioning.BuildInfo.Read(typeof(Program).Assembly).Version);
var app = builder.Build();
app.UseXdiaryRequestErrors();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<DigiTFactory.Libraries.CommandRepository.Postgres.EventStoreDbContext>().Database.Migrate();
    scope.ServiceProvider.GetRequiredService<ReadDbContext>().Database.Migrate();
}
app.UseXdiarySwagger();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
// ADR-035 (BE-163): GET /version — {version, commit, builtAt, digest}.
app.MapXdiaryVersion(typeof(Program).Assembly);
app.MapXdiaryMetrics();
app.Run();

public partial class Program { }
