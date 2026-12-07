# Graph Report - 6-msa  (2026-12-07)

## Corpus Check
- 1071 files · ~136,650 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 38 file(s) not represented in the graph (top: (none) 26, .config 11, .props 1)

## Summary
- 7273 nodes · 22789 edges · 261 communities (215 shown, 46 thin omitted)
- Extraction: 93% EXTRACTED · 7% INFERRED · 0% AMBIGUOUS · INFERRED: 1512 edges (avg confidence: 0.83)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `bba0b652`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- IObserver
- Guid
- AggregateResult
- XDiary.Contracts
- microsoft_entityframeworkcore
- IClientAnemicModel
- IActionResult
- IReadOnlyList
- microsoft_extensions_dependencyinjection
- Task
- xunit
- digitfactory_libraries_seedworks_tacticalpatterns
- IAppleHealthGatewayAnemicModel
- mediatr
- ICatalogAnemicModel
- AggregateResultExtensions.Model
- Journal.Api
- Catalog.Api
- DailyMetrics.Api
- Fact
- Notifier
- Privacy.IntegrationTests
- Catalog.Domain
- SomaticSeries.Api
- AppleHealthGateway.Api
- GarminGateway.Api
- IServiceScopeFactory
- MigrationBuilder
- Partners.Api
- XDiary.Contracts.csproj
- SomaticSeries.Domain
- DailyMetrics.Domain.Abstraction
- AnemicModel
- Privacy.Domain
- ISomaticSeriesAnemicModel
- AppleHealthGateway.Domain.Abstraction
- digitfactory_libraries_seedworks_invariants
- IGarminGatewayAnemicModel
- EventStoreDbContext
- IDomainEvent
- JournalReadModel
- Analytics.Api.csproj
- HttpGet
- HttpClient
- ModelBuilder
- ClientReadModel
- IHealthCheck
- Aggregate.CreateInstance
- IPartnerAnemicModel
- ApiFact
- Client.Api
- IPrivacy
- AnalyticsPrecomputeService
- IBoundedContextDescription
- CatalogReadModel
- ClientStandApi
- PartnersController
- DateTime
- ClientSnapshot
- JournalClient
- AnemicModel
- DailyMetricsReadModel
- GarminSyncReadModel
- AnemicModel
- IReadModelStore
- services
- ITestOutputHelper
- Exception
- AppleHealthGatewayApiFixture
- IRequest
- IValueObject
- GarminGatewayApiFixture
- JournalApiFixture
- DailyMetricsApiFixture
- PartnersDirectoryReadModel
- PartnersReadModel
- RecordInvariantTests.StartManual
- AnemicModel
- ClientReadModelEndToEndTests.Register_Then_Read_FromDb
- OutboxDbContext
- PortabilityApiFixture
- SomaticSeriesReadModel
- JournalWebApplicationFactory
- AnemicModel
- Notifier
- CsvDocumentReadModel
- PinCredentialReadModel
- AppleImportReadModel
- CatalogApiFixture
- ClientApiFixture
- PrivacyApiFixture
- MetricsExtensions
- IEventBusConsumer
- Notifier
- E2EInfra
- PartnerEventHandler
- SomaticSeriesApiFixture
- AnemicModel.GetValueObjects
- JournalValueObjectsJsonTests
- JournalApiTestBase
- PrivacyWebApplicationFactory
- IPinCredentialAggregate
- AnemicModel
- AnemicModel
- MethodInfo
- ICatalogAggregate
- PartnersWebApplicationFactory
- postgres
- FactAttribute
- apple-health-gateway
- catalog
- daily-metrics
- garmin-gateway
- journal
- BusAdapter
- partners
- portability
- postgres
- Analytics.Domain.Models
- TypeFormatter
- CatalogWebApplicationFactory
- ClientWebApplicationFactory
- DailyMetricsApiTestBase.AssertStatusAsync
- GarminGatewayApiTestBase.AssertStatusAsync
- AnemicModel
- PortabilityWebApplicationFactory
- Aggregate
- SomaticSeriesWebApplicationFactory
- DailyMetricsProjectionTests.FullModel
- IPartnerAggregate
- Notifier
- ISomaticSeriesAggregate
- AppleHealthGatewayApiTestBase.AssertStatusAsync
- Aggregate
- microsoft_extensions_configuration
- FakeConfig
- GarminConnectionState
- Analytics.Api.Precompute
- RecordInput
- CatalogEventBusProjectionTests.Bus_Publish_Projects_RealReadModel
- ChangePinHandler.Handle
- Dictionary
- TopLists
- JournalRecord
- GarminGatewayProjectionTests.FullModel
- PartnersReadModelEndToEndTests.Register_Then_Read_FromDb_KeepsClientId
- Aggregate
- Notifier
- ConnectHandler.Handle
- CatalogReadModelEndToEndTests.Command_Then_Read_FromDb_KeepsClientId
- IDisposable
- Aggregate
- JournalModelFactoryTests
- RecordLifecycleTests.Step
- Portability.Api
- IssueTokenHandler
- Aggregate
- GatewayBehaviorTests
- IEventBus
- Bounded Context Canvas: Журнал интимной активности
- Aggregate Design Canvas: Record (Запись / Акт)
- JournalReadModelEndToEndTests.StartManualEntry_Then_Read_FromDb_KeepsClientId
- Aggregate.CreateInstance
- PrivacyProjection.ApplyVos
- ApiGateway.csproj
- CorrelationCalculator.Calculate
- ClientTokenService
- IConfiguration
- ICredentials
- GarminGatewayCompositionRootTests.ResolvesRealAnemicRepository_NotLibraryStub
- Partners.Domain.Tests
- PartnersEventSourcingRepository
- Portability.Domain.Tests
- AnalyticsEvent
- Analytics.Api
- AppleHealthGatewayProjection.ApplyVos
- IHttpContextAccessor
- ICollectionFixture
- AnemicModel.GetValueObjects
- AggregateProvider
- RecentDefaultsView
- HttpActorProvider
- SomaticSeriesApiTests
- RequestErrorMiddleware
- analytics
- CorrelationResult
- Portability.IntegrationTests
- Portability.Storage
- ApiGateway — микросервис `api-gateway`
- DailyMetricDto
- AppleHealthGateway.ApiTests.csproj
- AnemicModel.GetValueObjects
- AddVersionToDailyMetricsRead
- GarminGateway.ApiTests.csproj
- PartnerSoftDeleteTests
- E2EInfra.LoginAsync
- Partners.ApiTests.csproj
- AnemicModel.GetValueObjects
- PortabilityGateway.IntegrationTests
- Portability.DomainServices
- PinHasher.Hash
- SomaticSeries.ApiTests.csproj
- SomaticSeriesStaleSkipTests.Build
- Query API: Журнал интимной активности (Journal)
- BC-Journal — микросервис `journal`
- IPartnerRoot
- Portability.InternalContracts
- HttpActorProvider
- Portability.Application
- ApiProbe.csproj
- ApiGateway.ApiTests.csproj
- BC-Analytics — микросервис `analytics`
- BC-AppleHealthGateway — микросервис `apple-health-gateway`
- BC-Catalog — микросервис `catalog`
- BC-DailyMetrics — микросервис `daily-metrics`
- BC-GarminGateway — микросервис `garmin-gateway`
- Command API: Журнал интимной активности (Journal)
- Materialized Views: Журнал интимной активности (Journal)
- BC-Partners — микросервис `partners`
- GenderEnumSpecification
- BC-Portability — микросервис `portability`
- Portability.Domain
- BC-Privacy — микросервис `privacy`
- BC-SomaticSeries — микросервис `somatic-series`
- HttpActorProvider
- GarminGatewayBusAdapterVersionTests.TwoCommands_WhenSavedTwice_ShouldProduceDistinctVersions
- HttpActorProvider
- system_globalization
- PrivacyBusAdapterVersionTests.TwoCommands_WhenSavedTwice_ShouldProduceDistinctVersions
- JwtVerifier
- AddEventStore
- AddVersionToAppleHealthRead
- AddVersionToCatalogRead
- RefreshClientTokenCommand
- AddEventStore
- AddVersionToGarminSyncRead
- DropOauthTokenFromGarminSyncRead
- Net10ModelChanges
- AddEventStore
- AddReadStores
- AddStateToJournalRead
- DefaultAnemicModel.Create
- AddClientIdToPartner
- AddOutbox
- AddEventStore
- AddEventStore
- AppleHealthGateway.IntegrationTests/AggregateTestCommand.cs
- HttpActorProvider
- DailyMetrics.Domain.Tests/AggregateTestCommand.cs
- DailyMetrics.IntegrationTests/AggregateTestCommand.cs
- HttpActorProvider
- GarminGateway.Domain.Tests/AggregateTestCommand.cs
- GarminGateway.IntegrationTests/AggregateTestCommand.cs
- When
- Partners.Domain.Tests/AggregateTestCommands.cs
- Partners.IntegrationTests/AggregateTestCommands.cs
- TestRunner.csproj
- AGENTS.md

## God Nodes (most connected - your core abstractions)
1. `XDiary.Contracts` - 227 edges
2. `IJournalAnemicModel` - 182 edges
3. `IJournal` - 154 edges
4. `IPartnerAnemicModel` - 96 edges
5. `ICatalogAnemicModel` - 94 edges
6. `ICatalog` - 84 edges
7. `IClientAnemicModel` - 83 edges
8. `IPartners` - 80 edges
9. `IClients` - 74 edges
10. `IDailyMetricsAnemicModel` - 74 edges

## Surprising Connections (you probably didn't know these)
- `Reason` --calls--> `SingleSourcePerClientSpecification`  [INFERRED]
  6-msa/BC-AppleHealthGateway/src/AppleHealthGateway.Domain/Specifications/SingleSourcePerClientValidator.cs → 6-msa/BC-AppleHealthGateway/src/AppleHealthGateway.Domain/Specifications/SingleSourcePerClientSpecification.cs
- `Items` --references--> `CatalogReadModel`  [EXTRACTED]
  6-msa/BC-Catalog/src/Catalog.Storage/ReadDbContext.cs → 6-msa/BC-Catalog/src/Catalog.InternalContracts/CatalogReadModel.cs
- `Reason` --calls--> `DateFormatSpecification`  [INFERRED]
  6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/DateFormatAssertion.cs → 6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/DateFormatSpecification.cs
- `Reason` --calls--> `NonNegativeSpecification`  [INFERRED]
  6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/HrvNonNegativeAssertion.cs → 6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/NonNegativeSpecification.cs
- `Reason` --calls--> `NonNegativeSpecification`  [INFERRED]
  6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/RestingHrNonNegativeAssertion.cs → 6-msa/BC-DailyMetrics/src/DailyMetrics.Domain/Specifications/NonNegativeSpecification.cs

## Import Cycles
- None detected.

## Communities (261 total, 46 thin omitted)

### Community 0 - "IObserver"
Cohesion: 0.02
Nodes (115): GetImportStateHandler, VerifyClientOtpHandler, GetClientByIdHandler, GetClientByPhoneHandler, AggregateCommandFactory, RecordHrvCommand, RecordRestingHrCommand, RecordSleepCommand (+107 more)

### Community 1 - "Guid"
Cohesion: 0.02
Nodes (21): GetCorrelationsHandler, CountingStore, AppleHealthGatewayEventSourcingRepository, CountingStore, CountingStore, ClientEventSourcingRepository, CountingStore, DailyMetricsEventSourcingRepository (+13 more)

### Community 2 - "AggregateResult"
Cohesion: 0.04
Nodes (75): AggregateTestCommands, AggregateTestCommands, AggregateTestCommands, AddAccessoriesCommand, AddPartnerCommand, AddPositionsCommand, CompleteCommand, DeleteRecordCommand (+67 more)

### Community 3 - "XDiary.Contracts"
Cohesion: 0.05
Nodes (19): Journal.Domain.Specifications, Portability.DomainServices, Journal.Storage, Portability.Domain, Journal.IntegrationTests, Portability.Api.Controllers, Journal.DomainServices, XDiary.Tests.Journal (+11 more)

### Community 4 - "microsoft_entityframeworkcore"
Cohesion: 0.06
Nodes (23): GarminGateway.Storage.Migrations.ReadStore, Partners.Storage, Portability.Storage.Migrations.EventStore, SomaticSeries.Storage.Migrations.EventStore, Catalog.Storage.Migrations.EventStore, Partners.Storage.Migrations, AppleHealthGateway.Storage.Migrations.ReadStore, Journal.Storage.Migrations.EventStore (+15 more)

### Community 5 - "IClientAnemicModel"
Cohesion: 0.03
Nodes (75): AggregateCommandFactory, UpdateProfileCommand, UpdateProfileHandler, VerifyClientOtpCommand, IClientAggregate, IClientAnemicModel, DisplayName, Gender (+67 more)

### Community 6 - "IActionResult"
Cohesion: 0.05
Nodes (18): AppleHealthGatewayController, CatalogController, ClientsController, DailyMetricsController, InternalDailyMetricsController, GetDailySeriesQuery, GarminApiError, GarminGatewayController (+10 more)

### Community 7 - "IReadOnlyList"
Cohesion: 0.04
Nodes (61): ListClientsHandler, ListClientsQuery, JournalPlacesHandler, JournalPlacesQuery, AggregateCommandFactory, CsvSerializer, IActorProvider, ClientId (+53 more)

### Community 8 - "microsoft_extensions_dependencyinjection"
Cohesion: 0.05
Nodes (22): Program, Program, Program, GarminGateway.Api.Events, Partners.IntegrationTests.Infrastructure, Partners.Application, Partners.IntegrationTests, Partners.Api (+14 more)

### Community 9 - "Task"
Cohesion: 0.04
Nodes (10): FakeReadStore, Upserts, PartnersApiFixture, Available, DatabaseName, Factory, Http, ProjectionCoverageTests (+2 more)

### Community 10 - "xunit"
Cohesion: 0.05
Nodes (30): Journal.IntegrationTests.Api, AppleHealthGateway.IntegrationTests.Api, SomaticSeries.IntegrationTests.Projections, DailyMetrics.IntegrationTests.Projections, Portability.IntegrationTests.Projections, AppleHealthGateway.ApiTests, Journal.IntegrationTests.Projections, SomaticSeries.IntegrationTests.Api (+22 more)

### Community 11 - "digitfactory_libraries_seedworks_tacticalpatterns"
Cohesion: 0.04
Nodes (15): Program, OtpChannelGuard, Client.Domain.Abstraction, Client.Domain.Specifications, Client.Domain.Implementation, Client.IntegrationTests, Client.Domain.Tests, Client.Domain (+7 more)

### Community 12 - "IAppleHealthGatewayAnemicModel"
Cohesion: 0.04
Nodes (59): AggregateCommandFactory, ConfigureCommand, ImportFileCommand, ConfigureHandler, ImportFileHandler, IActorProvider, ClientId, IAppleHealthGatewayAggregate (+51 more)

### Community 13 - "mediatr"
Cohesion: 0.05
Nodes (21): AggregateCommandFactory, Journal.Api.Controllers, Partners.Application.Queries, Partners.Domain, Journal.InternalContracts, Journal.Application.Queries, SomaticSeries.Application.Queries, Partners.InternalContracts (+13 more)

### Community 14 - "ICatalogAnemicModel"
Cohesion: 0.05
Nodes (37): CatalogEventStoreHandler, ArchiveCatalogItemCommand, ArchiveCatalogItemHandler, RemoveCatalogItemCommand, RemoveCatalogItemHandler, RenameCatalogItemCommand, RenameCatalogItemHandler, RestoreCatalogItemCommand (+29 more)

### Community 15 - "AggregateResultExtensions.Model"
Cohesion: 0.06
Nodes (36): AnemicModel, Archived, Brand, ClientId, CommandName, CorrelationToken, DeletedAt, FantasyPartner (+28 more)

### Community 16 - "Journal.Api"
Cohesion: 0.03
Nodes (79): Journal.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CommandRepository.Postgres (1.0.1), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0) (+71 more)

### Community 17 - "Catalog.Api"
Cohesion: 0.03
Nodes (77): Catalog.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+69 more)

### Community 18 - "DailyMetrics.Api"
Cohesion: 0.03
Nodes (76): DailyMetrics.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+68 more)

### Community 19 - "Fact"
Cohesion: 0.05
Nodes (9): PearsonCorrelationTest, SuiteSummaryTests, OtpChannelGuardTests, UpdateProfileTests, JournalArchitectureTests, JournalContractsTests, CommandEndpointsTests, HealthAndTransportTests (+1 more)

### Community 20 - "Notifier"
Cohesion: 0.03
Nodes (64): IOrgasms, Count, Participant, Rating, Types, IRecordRoot, Partners, StartedAt (+56 more)

### Community 21 - "Privacy.IntegrationTests"
Cohesion: 0.04
Nodes (69): Privacy.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+61 more)

### Community 22 - "Catalog.Domain"
Cohesion: 0.07
Nodes (16): Program, AggregateCommandFactory, Catalog.Domain.Abstraction, Catalog.Api.Controllers, Catalog.Application.Queries, Catalog.Api.Events, Catalog.InternalContracts, Catalog.DomainServices (+8 more)

### Community 23 - "SomaticSeries.Api"
Cohesion: 0.04
Nodes (68): SomaticSeries.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+60 more)

### Community 24 - "AppleHealthGateway.Api"
Cohesion: 0.04
Nodes (66): AppleHealthGateway.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+58 more)

### Community 25 - "GarminGateway.Api"
Cohesion: 0.04
Nodes (66): GarminGateway.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+58 more)

### Community 26 - "IServiceScopeFactory"
Cohesion: 0.05
Nodes (26): AppleHealthGatewayEventProjector, AppleHealthGatewayEventStoreHandler, AppleHealthGatewayBusAdapterVersionTests, CatalogEventProjector, ClientEventProjector, ClientEventStoreHandler, ClientBusAdapterVersionTests, DailyMetricsEventProjector (+18 more)

### Community 27 - "MigrationBuilder"
Cohesion: 0.05
Nodes (18): AddReadStores, AddReadStores, AddReadStores, AddVersionToClientRead, NoOpSnapshotOnly, AddReadStores, AddReadStores, AddVersionToJournalRead (+10 more)

### Community 28 - "Partners.Api"
Cohesion: 0.04
Nodes (62): Partners.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CommandRepository.Postgres (1.0.1), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0) (+54 more)

### Community 29 - "XDiary.Contracts.csproj"
Cohesion: 0.04
Nodes (50): net10.0, DigiTFactory.Libraries.Analyzers.Application (0.2.1), DigiTFactory.Libraries.SeedWorks (1.0.0), MediatR (12.4.1), MessagePack (2.5.307), Microsoft.NET.Sdk, net10.0, DigiTFactory.Libraries.Analyzers.Domain (0.8.2) (+42 more)

### Community 30 - "SomaticSeries.Domain"
Cohesion: 0.06
Nodes (21): RegisterDependencies, RegisterDependencies, RegisterDependencies, RegisterDependencies, RegisterDependencies, RegisterDependencies, RegisterDependencies, RegisterDependencies (+13 more)

### Community 31 - "DailyMetrics.Domain.Abstraction"
Cohesion: 0.07
Nodes (13): Program, DailyMetrics.Domain.Abstraction, DailyMetrics.IntegrationTests, DailyMetrics.Domain, DailyMetrics.Application.Commands, DailyMetrics.Api, DailyMetrics.Domain.Specifications, DailyMetrics.Api.Events (+5 more)

### Community 32 - "AnemicModel"
Cohesion: 0.06
Nodes (30): AnemicModel, ClientId, CommandName, ContraceptiveCount, Contraceptives, CorrelationToken, Costumes, CreatedAt (+22 more)

### Community 33 - "Privacy.Domain"
Cohesion: 0.09
Nodes (17): Program, Privacy.DomainServices, Privacy.Api, Privacy.Api.Events, Privacy.InternalContracts, Privacy.Application.Security, Privacy.IntegrationTests, Privacy.Domain.Abstraction (+9 more)

### Community 34 - "ISomaticSeriesAnemicModel"
Cohesion: 0.06
Nodes (30): AggregateCommandFactory, RecordPointCommand, ISomaticPointRoot, T, ISomaticSeriesAnemicModel, BodyBattery, ClientId, Hr (+22 more)

### Community 35 - "AppleHealthGateway.Domain.Abstraction"
Cohesion: 0.09
Nodes (14): AppleHealthGateway.InternalContracts, AppleHealthGateway.Api.Controllers, AppleHealthGateway.Application, AppleHealthGateway.Application.Queries, AppleHealthGateway.DomainServices, AppleHealthGateway.Domain.Specifications, AppleHealthGateway.Domain, AppleHealthGateway.Domain.Abstraction (+6 more)

### Community 36 - "digitfactory_libraries_seedworks_invariants"
Cohesion: 0.09
Nodes (13): Program, GarminGateway.Api.Contracts, GarminGateway.Application.Commands, GarminGateway.Api, GarminGateway.Domain.Abstraction, GarminGateway.DomainServices, GarminGateway.Domain.Specifications, GarminGateway.Api.Controllers (+5 more)

### Community 37 - "IGarminGatewayAnemicModel"
Cohesion: 0.08
Nodes (28): FetchActivitiesCommand, IGarminGatewayAnemicModel, Credentials, LastSync, Root, SyncConfig, IGarminGateway, DefaultAnemicModel (+20 more)

### Community 38 - "EventStoreDbContext"
Cohesion: 0.08
Nodes (26): AppleHealthGatewayCompositionRootTests, AppleHealthGatewayEventRehydrator, AppleHealthGatewayEventReplay, CatalogCompositionRootTests, CatalogEventRehydrator, CatalogEventReplay, CatalogEventSourcingRepository, ClientCompositionRootTests (+18 more)

### Community 39 - "IDomainEvent"
Cohesion: 0.08
Nodes (4): AppleHealthGatewayEventHandler, CatalogEventHandler, PrivacyEventHandler, DependencyMetrics

### Community 40 - "JournalReadModel"
Cohesion: 0.06
Nodes (31): JournalProjection, ProjectionIdempotencyTests, ProjectionCoverageTests, JournalReadModel, ClientId, ContraceptiveCount, Contraceptives, Costumes (+23 more)

### Community 41 - "Analytics.Api.csproj"
Cohesion: 0.05
Nodes (42): net10.0, DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), MediatR (12.4.1), Microsoft.AspNetCore.Authentication.JwtBearer (10.0.15), Swashbuckle.AspNetCore (6.9.0), System.IdentityModel.Tokens.Jwt (8.23.0) (+34 more)

### Community 42 - "HttpGet"
Cohesion: 0.09
Nodes (6): AnalyticsController, AnalyticsSnapshot, GetImportStateQuery, GetSyncStateQuery, JournalFantasiesQuery, GetDocumentQuery

### Community 43 - "HttpClient"
Cohesion: 0.07
Nodes (21): E2ESession, E2EInfra, BaseUrl, Enabled, Otp, E2ESession, E2EInfra, BaseUrl (+13 more)

### Community 44 - "ModelBuilder"
Cohesion: 0.07
Nodes (21): EventStoreDbContextModelSnapshot, ReadDbContextModelSnapshot, EventStoreDbContextModelSnapshot, ReadDbContextModelSnapshot, EventStoreDbContextModelSnapshot, ReadDbContextModelSnapshot, EventStoreDbContextModelSnapshot, ReadDbContextModelSnapshot (+13 more)

### Community 45 - "ClientReadModel"
Cohesion: 0.08
Nodes (19): ClientEventHandler, ClientProjection, StringValueObject, ClientProjectionTests, ClientStaleSkipTests, FakeReadRepo, FakeReadStore, ClientReadModel (+11 more)

### Community 46 - "IHealthCheck"
Cohesion: 0.06
Nodes (20): DbHealthCheck, DbHealthCheck, DbHealthCheck, DbHealthCheck, DbHealthCheck, DbHealthCheck, DbHealthCheck, DbHealthCheck (+12 more)

### Community 47 - "Aggregate.CreateInstance"
Cohesion: 0.15
Nodes (3): AggregateOperationBuilderTests, RecordAggregateMethodTests, RecordCoverageTests

### Community 48 - "IPartnerAnemicModel"
Cohesion: 0.12
Nodes (13): UpdatePartnerProfileCommand, UpdatePartnerProfileHandler, IPartnerAnemicModel, ClientId, DeletedAt, Gender, Notes, Photo (+5 more)

### Community 49 - "ApiFact"
Cohesion: 0.12
Nodes (11): E2EInfra, BaseUrl, Enabled, Otp, SomaticAnalyticsApiTests, AppleHealthContractTests, AuthApiTests, GarminConnectionContractTests (+3 more)

### Community 50 - "Client.Api"
Cohesion: 0.05
Nodes (39): Client.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+31 more)

### Community 51 - "IPrivacy"
Cohesion: 0.13
Nodes (16): IPinCredentialAnemicModel, Locked, Root, IPrivacy, CurrentPinCandidate, Value, CurrentPinMatchesValidator, DomainResult (+8 more)

### Community 52 - "AnalyticsPrecomputeService"
Cohesion: 0.08
Nodes (8): BffController, AnalyticsPrecomputeService, HttpDailyMetricsEventPublisher, IDailyMetricsEventPublisher, HttpJournalEventPublisher, PartnerEventPublisher, HttpSomaticSeriesEventPublisher, ISomaticSeriesEventPublisher

### Community 53 - "IBoundedContextDescription"
Cohesion: 0.05
Nodes (35): AnalyticsBoundedContextDescription, ContextName, MicroserviceVersion, IAnalytics, AppleHealthGatewayBoundedContextDescription, ContextName, MicroserviceVersion, CatalogBoundedContextDescription (+27 more)

### Community 54 - "CatalogReadModel"
Cohesion: 0.09
Nodes (23): CatalogProjection, GetCatalogItemByIdHandler, GetCatalogItemByIdQuery, ListCatalogItemsHandler, ListCatalogItemsQuery, StringValueObject, CatalogDeleteTests, FakeReadRepo (+15 more)

### Community 55 - "ClientStandApi"
Cohesion: 0.21
Nodes (3): ClientStandApi, Otp, ContractChainTests

### Community 56 - "PartnersController"
Cohesion: 0.11
Nodes (6): GetClientByIdQuery, PartnersController, GetPartnerByIdQuery, PartnersControllerIsolationTests, StubMediator, Result

### Community 57 - "DateTime"
Cohesion: 0.07
Nodes (11): AddEventStore, AddDeletedAtToCatalogRead, IOtpRateLimiter, OtpRateLimiter, FakeRateLimiter, AddEventStore, AddEventStore, PartnersEventDto (+3 more)

### Community 58 - "ClientSnapshot"
Cohesion: 0.08
Nodes (26): ClientSnapshot, Correlations, Distribution, Physio, Summary30, Summary90, SummaryAll, Thresholds (+18 more)

### Community 59 - "JournalClient"
Cohesion: 0.14
Nodes (3): ApiResponse, JournalClient, ClientId

### Community 60 - "AnemicModel"
Cohesion: 0.15
Nodes (14): AggregateTestCommand, AnemicModel, CommandName, CorrelationToken, Credentials, Id, LastSync, Root (+6 more)

### Community 61 - "DailyMetricsReadModel"
Cohesion: 0.09
Nodes (20): DailyMetricsEventHandler, DailyMetricsStaleSkipTests, FakeReadRepo, FakeReadStore, DailyMetricsReadModel, ClientId, Date, Hrv (+12 more)

### Community 62 - "GarminSyncReadModel"
Cohesion: 0.09
Nodes (18): GarminGatewayEventHandler, Credentials, GarminGatewayStaleSkipTests, FakeReadRepo, FakeReadStore, GarminSyncReadModel, ApiKey, ClientId (+10 more)

### Community 63 - "AnemicModel"
Cohesion: 0.11
Nodes (16): AnemicModel, CommandName, CorrelationToken, DisplayName, Gender, Id, OtpAttempts, OtpCode (+8 more)

### Community 64 - "IReadModelStore"
Cohesion: 0.10
Nodes (13): JournalEventHandler, JournalEventProjector, OrgasmsJsonConverter, JournalDefaultsReadModel, ClientId, Contraceptives, Fantasies, Id (+5 more)

### Community 65 - "services"
Cohesion: 0.06
Nodes (32): image, build, depends_on, environment, ports, image, context, dockerfile (+24 more)

### Community 66 - "ITestOutputHelper"
Cohesion: 0.06
Nodes (16): AppleHealthGatewayEventBusProjectionTests, DatabaseCreationTests, CatalogEventBusProjectionTests, DatabaseCreationTests, ClientEventBusProjectionTests, DatabaseCreationTests, DailyMetricsEventBusProjectionTests, DatabaseCreationTests (+8 more)

### Community 67 - "Exception"
Cohesion: 0.08
Nodes (3): DuplicatePhoneException, AggregateCompletion, AggregateCompletion

### Community 68 - "AppleHealthGatewayApiFixture"
Cohesion: 0.09
Nodes (12): AppleHealthGatewayApiCollectionDefinition, AppleHealthGatewayApiFixture, Available, DatabaseName, Factory, Http, AppleHealthGatewayTestDatabase, AdminConnectionString (+4 more)

### Community 69 - "IRequest"
Cohesion: 0.08
Nodes (15): GetClientByPhoneQuery, SyncCommand, SyncConfigDto, LinkPartnerClientCommand, LinkPartnerClientHandler, RemovePartnerCommand, RemovePartnerHandler, UnlinkPartnerClientCommand (+7 more)

### Community 70 - "IValueObject"
Cohesion: 0.12
Nodes (4): StringListValueObject, PortabilityProjection, Invariants, ClientIdValueObject

### Community 71 - "GarminGatewayApiFixture"
Cohesion: 0.09
Nodes (12): GarminGatewayApiCollectionDefinition, GarminGatewayApiFixture, Available, DatabaseName, Factory, Http, GarminGatewayTestDatabase, AdminConnectionString (+4 more)

### Community 72 - "JournalApiFixture"
Cohesion: 0.09
Nodes (10): InternalJournalController, JournalQueryHelper, ListRecordsQuery, RecentDefaultsQuery, JournalApiFixture, Available, DatabaseName, Factory (+2 more)

### Community 73 - "DailyMetricsApiFixture"
Cohesion: 0.10
Nodes (12): DailyMetricsApiCollectionDefinition, DailyMetricsApiFixture, Available, DatabaseName, Factory, Http, DailyMetricsTestDatabase, AdminConnectionString (+4 more)

### Community 74 - "PartnersDirectoryReadModel"
Cohesion: 0.09
Nodes (18): DatabaseCreationTests, PartnersDirectoryReadModel, ClientId, DeletedAt, Id, Name, PartnerId, ReadDbContext (+10 more)

### Community 75 - "PartnersReadModel"
Cohesion: 0.08
Nodes (15): ListPartnersQuery, PartnerEventBusProjectionTests, FakePublisher, FakeRead, FakeReadStore, Paging, PartnersReadModel, ClientId (+7 more)

### Community 76 - "RecordInvariantTests.StartManual"
Cohesion: 0.16
Nodes (8): GatewayRoutes, GatewayRoutesTests, Orgasms, Count, Participant, Rating, Types, RecordInvariantTests

### Community 77 - "AnemicModel"
Cohesion: 0.12
Nodes (14): AnemicModel, CommandName, CorrelationToken, Id, ImportConfig, LastImport, ProcessedFiles, Root (+6 more)

### Community 78 - "ClientReadModelEndToEndTests.Register_Then_Read_FromDb"
Cohesion: 0.12
Nodes (11): IOtpSender, RegisterClientCommand, RegisterClientHandler, RegisterClientResult, LogOtpSender, SmsOtpSender, TelegramOtpSender, PhoneFormatSpecification (+3 more)

### Community 79 - "OutboxDbContext"
Cohesion: 0.09
Nodes (16): JournalHostSmokeTest, PartnerHostSmokeTest, OutboxDbContext, Outbox, OutboxDbContextFactory, ReadDbContext, PartnersRead, ReadDbContextFactory (+8 more)

### Community 80 - "PortabilityApiFixture"
Cohesion: 0.14
Nodes (9): PortabilityApiTests, PortabilityApiCollectionDefinition, PortabilityApiFixture, Available, DatabaseName, Factory, Http, ProjectionCoverageTests (+1 more)

### Community 81 - "SomaticSeriesReadModel"
Cohesion: 0.12
Nodes (13): SomaticSeriesEventHandler, SomaticSeriesProjection, IntValueObject, SomaticSeriesProjectionTests, SomaticSeriesReadModel, BodyBattery, ClientId, Hr (+5 more)

### Community 82 - "JournalWebApplicationFactory"
Cohesion: 0.10
Nodes (8): Program, JournalTestDatabase, AdminConnectionString, Available, JournalWebApplicationFactory, ConnectionString, DatabaseName, TestAuthHandler

### Community 83 - "AnemicModel"
Cohesion: 0.11
Nodes (15): AnemicModel, ClientId, CommandName, CorrelationToken, Hrv, Id, RestingHr, Root (+7 more)

### Community 84 - "Notifier"
Cohesion: 0.09
Nodes (23): IGarminGatewayAggregate, Credentials, LastSync, Root, SyncConfig, IGarminSyncRoot, ClientId, SourceId (+15 more)

### Community 85 - "CsvDocumentReadModel"
Cohesion: 0.14
Nodes (12): PortabilityEventHandler, PortabilityStaleSkipTests, FakeReadRepo, FakeReadStore, CsvDocumentReadModel, ClientId, Headers, Id (+4 more)

### Community 86 - "PinCredentialReadModel"
Cohesion: 0.13
Nodes (15): PrivacyStaleSkipTests, FakeReadRepo, FakeReadStore, PinCredentialReadModel, ClientId, Hash, HasPin, Id (+7 more)

### Community 87 - "AppleImportReadModel"
Cohesion: 0.14
Nodes (13): AppleHealthGatewayStaleSkipTests, FakeReadRepo, FakeReadStore, AppleImportReadModel, ClientId, Id, LastImport, Metrics (+5 more)

### Community 88 - "CatalogApiFixture"
Cohesion: 0.16
Nodes (6): CatalogApiTests, CatalogApiFixture, Available, DatabaseName, Factory, ProjectionCoverageTests

### Community 89 - "ClientApiFixture"
Cohesion: 0.15
Nodes (6): ClientApiTests, ClientApiFixture, Available, DatabaseName, Factory, ProjectionCoverageTests

### Community 90 - "PrivacyApiFixture"
Cohesion: 0.16
Nodes (7): PrivacyApiTests, PrivacyApiFixture, Available, DatabaseName, Factory, Http, ProjectionCoverageTests

### Community 91 - "MetricsExtensions"
Cohesion: 0.09
Nodes (5): XDiary.Contracts.Versioning, MetricsExtensions, SwaggerExtensions, BuildInfo, VersionEndpointExtensions

### Community 92 - "IEventBusConsumer"
Cohesion: 0.12
Nodes (11): AppleHealthGatewayEventConsumer, CatalogEventConsumer, ClientEventConsumer, DailyMetricsEventConsumer, GarminGatewayEventConsumer, JournalEventConsumer, OutboxDispatcher, PartnerEventConsumer (+3 more)

### Community 93 - "Notifier"
Cohesion: 0.09
Nodes (19): ICatalogItemRoot, Kind, Name, CatalogItemRoot, Notifier, Archived, Brand, ClientId (+11 more)

### Community 94 - "E2EInfra"
Cohesion: 0.13
Nodes (7): E2EInfra, BaseUrl, Enabled, Otp, ProjectionBudget, ReadyBudget, E2ESession

### Community 95 - "PartnerEventHandler"
Cohesion: 0.28
Nodes (9): PartnerEventHandler, PartnerProjection, Diff, PartnerEventHandlerTests, FakePublisher, FakeRead, FakeReadStore, FakeStore (+1 more)

### Community 96 - "SomaticSeriesApiFixture"
Cohesion: 0.12
Nodes (7): SomaticSeriesApiFixture, Available, DatabaseName, Factory, Http, ProjectionCoverageTests, Paging

### Community 97 - "AnemicModel.GetValueObjects"
Cohesion: 0.13
Nodes (9): Invariants, ClientIdValueObject, AccessoriesValue, OriginValue, BoolValueObject, IntValueObject, OrgasmsListValueObject, StringValueObject (+1 more)

### Community 98 - "JournalValueObjectsJsonTests"
Cohesion: 0.15
Nodes (5): ContraceptionValue, DurationValue, PlaceValue, PositionsValue, JournalValueObjectsJsonTests

### Community 99 - "JournalApiTestBase"
Cohesion: 0.11
Nodes (7): AuthorTests, JournalApiTestBase, Fixture, Unavailable, MetricsEndpointTests, VersionEndpointTests, RebuildProjectionTests

### Community 100 - "PrivacyWebApplicationFactory"
Cohesion: 0.12
Nodes (8): PrivacyTestDatabase, AdminConnectionString, Available, PrivacyWebApplicationFactory, ConnectionString, DatabaseName, SigningKey, JwtSigningKey

### Community 101 - "IPinCredentialAggregate"
Cohesion: 0.15
Nodes (7): IPinCredentialAggregate, Locked, Root, DefaultAnemicModel, AggregateCompletion, AggregateProvider, BusAdapter

### Community 102 - "AnemicModel"
Cohesion: 0.17
Nodes (10): AnemicModel, CommandName, CorrelationToken, Id, Locked, Root, SubjectName, Version (+2 more)

### Community 103 - "AnemicModel"
Cohesion: 0.16
Nodes (12): AnemicModel, BodyBattery, ClientId, CommandName, CorrelationToken, Hr, Id, Root (+4 more)

### Community 104 - "MethodInfo"
Cohesion: 0.09
Nodes (6): AnalyticsCoverageTests, AppleImportCoverageTests, GarminSyncCoverageTests, PartnerCoverageTests, CsvDocumentCoverageTests, SomaticPointCoverageTests

### Community 105 - "ICatalogAggregate"
Cohesion: 0.17
Nodes (5): ICatalogAggregate, DefaultAnemicModel, AggregateCompletion, AggregateProvider, BusAdapter

### Community 106 - "PartnersWebApplicationFactory"
Cohesion: 0.13
Nodes (7): DatabaseCreationTests, PartnersTestDatabase, AdminConnectionString, Available, PartnersWebApplicationFactory, ConnectionString, DatabaseName

### Community 107 - "postgres"
Cohesion: 0.09
Nodes (21): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__PrivacyDb, Jwt__SigningKey, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER (+13 more)

### Community 108 - "FactAttribute"
Cohesion: 0.10
Nodes (10): StandFactAttribute, ApiFactAttribute, ApiFactAttribute, StandFactAttribute, ApiFactAttribute, ApiFactAttribute, ApiFactAttribute, ApiFactAttribute (+2 more)

### Community 109 - "apple-health-gateway"
Cohesion: 0.10
Nodes (20): build, depends_on, environment, ports, context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__AppleHealthGatewayDb (+12 more)

### Community 111 - "catalog"
Cohesion: 0.10
Nodes (20): context, dockerfile, build, depends_on, environment, ports, ASPNETCORE_ENVIRONMENT, ConnectionStrings__CatalogDb (+12 more)

### Community 112 - "daily-metrics"
Cohesion: 0.10
Nodes (20): context, dockerfile, build, depends_on, environment, ports, ASPNETCORE_ENVIRONMENT, ConnectionStrings__DailyMetricsDb (+12 more)

### Community 113 - "garmin-gateway"
Cohesion: 0.10
Nodes (20): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__GarminGatewayDb, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, build (+12 more)

### Community 114 - "journal"
Cohesion: 0.10
Nodes (20): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__JournalDb, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, build (+12 more)

### Community 115 - "BusAdapter"
Cohesion: 0.22
Nodes (4): AggregateCompletion, BusAdapter, JournalAggregateCompletionTests, ControllableBus

### Community 116 - "partners"
Cohesion: 0.10
Nodes (20): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__PartnersDb, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, build (+12 more)

### Community 117 - "portability"
Cohesion: 0.10
Nodes (20): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__PortabilityDb, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, build (+12 more)

### Community 118 - "postgres"
Cohesion: 0.10
Nodes (20): context, dockerfile, ASPNETCORE_ENVIRONMENT, ConnectionStrings__SomaticSeriesDb, POSTGRES_DB, POSTGRES_PASSWORD, POSTGRES_USER, environment (+12 more)

### Community 119 - "Analytics.Domain.Models"
Cohesion: 0.13
Nodes (13): GetSummaryHandler, GetSummaryQuery, Period, Records, SummaryCards, AvgDuration, AvgRating, Orgasms (+5 more)

### Community 121 - "CatalogWebApplicationFactory"
Cohesion: 0.15
Nodes (7): CatalogTestDatabase, AdminConnectionString, Available, CatalogWebApplicationFactory, ConnectionString, DatabaseName, SigningKeyBase64

### Community 122 - "ClientWebApplicationFactory"
Cohesion: 0.15
Nodes (7): ClientTestDatabase, AdminConnectionString, Available, ClientWebApplicationFactory, ConnectionString, DatabaseName, SigningKeyBase64

### Community 123 - "DailyMetricsApiTestBase.AssertStatusAsync"
Cohesion: 0.18
Nodes (5): DailyMetricsApiTestBase, Fixture, Unavailable, DailyMetricsEndpointsTests, ProjectionCoverageTests

### Community 124 - "GarminGatewayApiTestBase.AssertStatusAsync"
Cohesion: 0.18
Nodes (5): GarminGatewayApiTestBase, Fixture, Unavailable, GarminGatewayEndpointsTests, ProjectionCoverageTests

### Community 125 - "AnemicModel"
Cohesion: 0.13
Nodes (14): AnemicModel, ClientId, CommandName, CorrelationToken, Id, Invariants, Kind, Root (+6 more)

### Community 126 - "PortabilityWebApplicationFactory"
Cohesion: 0.15
Nodes (7): PortabilityTestDatabase, AdminConnectionString, Available, PortabilityWebApplicationFactory, ConnectionString, DatabaseName, SigningKey

### Community 127 - "Aggregate"
Cohesion: 0.11
Nodes (16): IPinCredentialRoot, ClientId, Hash, Iterations, Salt, Aggregate, CommandName, CorrelationToken (+8 more)

### Community 128 - "SomaticSeriesWebApplicationFactory"
Cohesion: 0.15
Nodes (7): SomaticSeriesTestDatabase, AdminConnectionString, Available, SomaticSeriesWebApplicationFactory, ConnectionString, DatabaseName, SigningKey

### Community 129 - "DailyMetricsProjectionTests.FullModel"
Cohesion: 0.17
Nodes (6): DailyMetricsProjection, Invariants, ClientIdValueObject, IntValueObject, Sleep, DailyMetricsProjectionTests

### Community 130 - "IPartnerAggregate"
Cohesion: 0.22
Nodes (4): IPartnerAggregate, AggregateCompletion, AggregateProvider, BusAdapter

### Community 131 - "Notifier"
Cohesion: 0.12
Nodes (14): Notifier, ClientId, CommandName, CorrelationToken, DeletedAt, Gender, Id, Invariants (+6 more)

### Community 132 - "ISomaticSeriesAggregate"
Cohesion: 0.20
Nodes (7): ISomaticSeriesAggregate, BodyBattery, ClientId, Hr, Root, DefaultAnemicModel, AggregateProvider

### Community 133 - "AppleHealthGatewayApiTestBase.AssertStatusAsync"
Cohesion: 0.20
Nodes (5): AppleHealthGatewayApiTestBase, Fixture, Unavailable, AppleHealthGatewayEndpointsTests, ProjectionCoverageTests

### Community 134 - "Aggregate"
Cohesion: 0.12
Nodes (16): Aggregate, Archived, Brand, ClientId, CommandName, CorrelationToken, DeletedAt, FantasyPartner (+8 more)

### Community 135 - "microsoft_extensions_configuration"
Cohesion: 0.18
Nodes (5): RateLimitPolicy, TestOtpPolicy, Client.Application, Client.Application.Abstraction, Client.Application.Security

### Community 136 - "FakeConfig"
Cohesion: 0.18
Nodes (3): RateLimitPolicyTests, FakeConfig, this[]

### Community 137 - "GarminConnectionState"
Cohesion: 0.18
Nodes (9): GarminConnectionState, Connected, LastSync, Metrics, RequiresReauth, SourceId, TokenExpiry, WindowDays (+1 more)

### Community 138 - "Analytics.Api.Precompute"
Cohesion: 0.15
Nodes (5): PearsonCorrelation, Analytics.Api.Precompute, Analytics.Application, XDiary.Tests.AnalyticsPrivacy, Analytics.Domain.Tests

### Community 139 - "RecordInput"
Cohesion: 0.17
Nodes (9): SummaryCalculator, RecordInput, DurationMin, OrgasmMeRating, OrgasmPartnerRating, OrgasmsMe, OrgasmsPartner, StartedAt (+1 more)

### Community 140 - "CatalogEventBusProjectionTests.Bus_Publish_Projects_RealReadModel"
Cohesion: 0.22
Nodes (5): CatalogStaleSkipTests, FakeReadRepo, FakeReadStore, ReadDbContext, Items

### Community 141 - "ChangePinHandler.Handle"
Cohesion: 0.26
Nodes (5): AggregateCommandFactory, PinFormatSpecification, Reason, Paging, RequestValidationException

### Community 143 - "TopLists"
Cohesion: 0.17
Nodes (11): CountEntry, Count, Key, Distribution, Hours, Weekdays, TopLists, Fantasies (+3 more)

### Community 144 - "JournalRecord"
Cohesion: 0.13
Nodes (14): JournalRecord, ClientId, DurationMin, Fantasies, Id, Orgasms, Partners, Place (+6 more)

### Community 145 - "GarminGatewayProjectionTests.FullModel"
Cohesion: 0.20
Nodes (5): GarminGatewayProjection, Invariants, StringValueObject, SyncConfig, GarminGatewayProjectionTests

### Community 146 - "PartnersReadModelEndToEndTests.Register_Then_Read_FromDb_KeepsClientId"
Cohesion: 0.22
Nodes (8): RegisterPartnerCommand, RegisterPartnerHandler, IActorProvider, ClientId, PartnersReadModelEndToEndTests, FakePublisher, StubActor, ClientId

### Community 147 - "Aggregate"
Cohesion: 0.13
Nodes (14): Aggregate, ClientId, CommandName, CorrelationToken, DeletedAt, Gender, Id, Invariants (+6 more)

### Community 148 - "Notifier"
Cohesion: 0.15
Nodes (10): Notifier, CommandName, CorrelationToken, Id, Invariants, Locked, Root, SubjectName (+2 more)

### Community 149 - "ConnectHandler.Handle"
Cohesion: 0.21
Nodes (4): AggregateCommandFactory, ConnectCommand, CredentialsDto, Paging

### Community 150 - "CatalogReadModelEndToEndTests.Command_Then_Read_FromDb_KeepsClientId"
Cohesion: 0.26
Nodes (7): AddCatalogItemCommand, AddCatalogItemHandler, IActorProvider, ClientId, CatalogReadModelEndToEndTests, StubActor, ClientId

### Community 151 - "IDisposable"
Cohesion: 0.23
Nodes (3): Subscription, Subscription, Subscription

### Community 152 - "Aggregate"
Cohesion: 0.15
Nodes (12): Aggregate, CommandName, CorrelationToken, Credentials, Id, Invariants, LastSync, Model (+4 more)

### Community 153 - "JournalModelFactoryTests"
Cohesion: 0.21
Nodes (4): DefaultAnemicModel, WhenIsoParser, Reason, JournalModelFactoryTests

### Community 154 - "RecordLifecycleTests.Step"
Cohesion: 0.33
Nodes (3): JournalIntegrationTest, JournalReadModelBuilder, RecordLifecycleTests

### Community 155 - "Portability.Api"
Cohesion: 0.15
Nodes (13): Portability.Api, net10.0, Autofac.Extensions.DependencyInjection (9.0.0), DigiTFactory.Libraries.Analyzers.CrossCutting (0.5.0), DigiTFactory.Libraries.Analyzers.Resilience (0.1.2), DigiTFactory.Libraries.CrossCutting (1.0.0), DigiTFactory.Libraries.EventBus.InMemory (1.0.0), DigiTFactory.Libraries.ReadRepository.Postgres (1.0.0) (+5 more)

### Community 156 - "IssueTokenHandler"
Cohesion: 0.29
Nodes (4): TokenService, IssueTokenCommand, IssueTokenHandler, TokenResponse

### Community 157 - "Aggregate"
Cohesion: 0.15
Nodes (12): Aggregate, BodyBattery, ClientId, CommandName, CorrelationToken, Hr, Id, Invariants (+4 more)

### Community 161 - "IEventBus"
Cohesion: 0.18
Nodes (3): AggregateCompletion, BusAdapter, BusAdapter

### Community 162 - "Bounded Context Canvas: Журнал интимной активности"
Cohesion: 0.17
Nodes (11): 10. Зависимости / интеграции, 1. Имя, 2. Назначение, 3. Стратегическая классификация, 4. Роль домена, 5. Входящая коммуникация (Inbound), 6. Исходящая коммуникация (Outbound), 7. Ubiquitous Language (+3 more)

### Community 163 - "Aggregate Design Canvas: Record (Запись / Акт)"
Cohesion: 0.17
Nodes (11): 1. Name (Имя), 2. Description (Описание), 3. State Transitions (Переходы состояний), 4. Enforced Invariants (Обязательные инварианты), 5. Corrective Policies (Компенсирующие действия), 6. Handled Commands (методы агрегата — по экранам визарда/CJM), 7. Created Events (Порождаемые события), 8. Throughput (Пропускная способность) (+3 more)

### Community 164 - "JournalReadModelEndToEndTests.StartManualEntry_Then_Read_FromDb_KeepsClientId"
Cohesion: 0.29
Nodes (7): StartManualEntryCommand, StartManualEntryHandler, IActorProvider, ClientId, JournalReadModelEndToEndTests, StubActor, ClientId

### Community 165 - "Aggregate.CreateInstance"
Cohesion: 0.26
Nodes (3): CsvDocumentAggregateTest, PortabilityIdempotencyTests, PortabilityProjectionTests

### Community 166 - "PrivacyProjection.ApplyVos"
Cohesion: 0.26
Nodes (4): PrivacyProjection, Invariants, BoolValueObject, PrivacyProjectionTests

### Community 167 - "ApiGateway.csproj"
Cohesion: 0.18
Nodes (9): net10.0, Microsoft.AspNetCore.Authentication.JwtBearer (10.0.15), Microsoft.NET.Sdk.Web, net10.0, Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk (+1 more)

### Community 170 - "IConfiguration"
Cohesion: 0.40
Nodes (3): TestOtpPolicyTests, FakeConfig, this[]

### Community 171 - "ICredentials"
Cohesion: 0.20
Nodes (7): ICredentials, ApiKey, OauthToken, TokenExpiry, CredentialsSpecification, Reason, TokenExpiry

### Community 172 - "GarminGatewayCompositionRootTests.ResolvesRealAnemicRepository_NotLibraryStub"
Cohesion: 0.25
Nodes (4): GarminGatewayCompositionRootTests, GarminGatewayEventRehydrator, GarminGatewayEventReplay, GarminGatewayEventSourcingRepository

### Community 173 - "Partners.Domain.Tests"
Cohesion: 0.18
Nodes (11): Partners.Domain.Tests, net10.0, coverlet.collector (6.0.2), DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.SeedWorks (1.0.0), DigiTFactory.Libraries.Testing (0.3.0), MessagePack (2.5.307), Microsoft.NET.Test.Sdk (18.12.0) (+3 more)

### Community 174 - "PartnersEventSourcingRepository"
Cohesion: 0.25
Nodes (4): PartnersCompositionRootTests, PartnersEventRehydrator, PartnersEventReplay, PartnersEventSourcingRepository

### Community 175 - "Portability.Domain.Tests"
Cohesion: 0.18
Nodes (11): Portability.Domain.Tests, net10.0, coverlet.collector (6.0.2), DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.SeedWorks (1.0.0), DigiTFactory.Libraries.Testing (0.3.0), MessagePack (2.5.307), Microsoft.NET.Test.Sdk (18.12.0) (+3 more)

### Community 176 - "AnalyticsEvent"
Cohesion: 0.20
Nodes (10): AnalyticsEvent, BodyBattery, Date, EventType, Hr, Id, Record, SleepScore (+2 more)

### Community 177 - "Analytics.Api"
Cohesion: 0.20
Nodes (9): applicationUrl, commandName, dotnetRunMessages, environmentVariables, launchBrowser, ASPNETCORE_ENVIRONMENT, profiles, Analytics.Api (+1 more)

### Community 178 - "AppleHealthGatewayProjection.ApplyVos"
Cohesion: 0.27
Nodes (4): AppleHealthGatewayProjection, Invariants, StringListValueObject, StringValueObject

### Community 179 - "IHttpContextAccessor"
Cohesion: 0.20
Nodes (6): HttpActorProvider, ClientId, HttpActorProvider, ClientId, HttpActorProvider, ClientId

### Community 180 - "ICollectionFixture"
Cohesion: 0.20
Nodes (6): CatalogApiCollectionDefinition, ClientApiCollectionDefinition, JournalApiCollectionDefinition, PartnersApiCollectionDefinition, PrivacyApiCollectionDefinition, SomaticSeriesApiCollectionDefinition

### Community 181 - "AnemicModel.GetValueObjects"
Cohesion: 0.29
Nodes (5): Invariants, BoolValueObject, DateTimeValueObject, IntValueObject, NullableStringValueObject

### Community 183 - "RecentDefaultsView"
Cohesion: 0.20
Nodes (10): PartnerRef, Id, Name, RecentDefaultsView, LastContraceptives, LastFantasies, LastPartner, LastPlace (+2 more)

### Community 184 - "HttpActorProvider"
Cohesion: 0.38
Nodes (5): HttpActorProvider, ClientId, HttpActorProviderTests, StubHttpContextAccessor, HttpContext

### Community 187 - "analytics"
Cohesion: 0.22
Nodes (8): build, environment, ports, context, dockerfile, ASPNETCORE_ENVIRONMENT, services, analytics

### Community 188 - "CorrelationResult"
Cohesion: 0.22
Nodes (8): GetCorrelationsQuery, Metrics, Records, CorrelationResult, Coefficient, Explanation, Label, N

### Community 189 - "Portability.IntegrationTests"
Cohesion: 0.22
Nodes (9): Portability.IntegrationTests, net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.AspNetCore.Mvc.Testing (10.0.15), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2) (+1 more)

### Community 190 - "Portability.Storage"
Cohesion: 0.22
Nodes (9): Portability.Storage, net10.0, DigiTFactory.Libraries.Analyzers.Storage (0.2.1), DigiTFactory.Libraries.CommandRepository.Postgres (1.0.1), DigiTFactory.Libraries.SeedWorks (1.0.0), MessagePack (2.5.307), Microsoft.EntityFrameworkCore (10.0.15), Npgsql.EntityFrameworkCore.PostgreSQL (10.0.4) (+1 more)

### Community 191 - "ApiGateway — микросервис `api-gateway`"
Cohesion: 0.25
Nodes (7): ApiGateway — микросервис `api-gateway`, BFF, JWT (stateless), Маршруты (ReverseProxy), Назначение, Сборка, Связь с артефактами

### Community 192 - "DailyMetricDto"
Cohesion: 0.25
Nodes (7): DailyMetricDto, Date, Hrv, RestingHr, SleepDurationMin, SleepScore, Stress

### Community 193 - "AppleHealthGateway.ApiTests.csproj"
Cohesion: 0.25
Nodes (7): net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 194 - "AnemicModel.GetValueObjects"
Cohesion: 0.36
Nodes (4): Invariants, BoolValueObject, ClientIdValueObject, DeletedAtValueObject

### Community 196 - "GarminGateway.ApiTests.csproj"
Cohesion: 0.25
Nodes (7): net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 198 - "E2EInfra.LoginAsync"
Cohesion: 0.29
Nodes (5): E2EInfra, BaseUrl, Enabled, Otp, E2ESession

### Community 199 - "Partners.ApiTests.csproj"
Cohesion: 0.25
Nodes (7): net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 200 - "AnemicModel.GetValueObjects"
Cohesion: 0.36
Nodes (4): Invariants, ClientIdValueObject, DeletedAtValueObject, StringValueObject

### Community 201 - "PortabilityGateway.IntegrationTests"
Cohesion: 0.25
Nodes (8): PortabilityGateway.IntegrationTests, net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 202 - "Portability.DomainServices"
Cohesion: 0.25
Nodes (8): Portability.DomainServices, net10.0, DigiTFactory.Libraries.Analyzers.DomainServices (0.6.5), DigiTFactory.Libraries.CommandRepository.Postgres (1.0.1), DigiTFactory.Libraries.SeedWorks (1.0.0), MessagePack (2.5.307), Microsoft.Extensions.Logging.Abstractions (10.0.15), Microsoft.NET.Sdk

### Community 204 - "SomaticSeries.ApiTests.csproj"
Cohesion: 0.25
Nodes (7): net10.0, DigiTFactory.Libraries.Analyzers.Testing (0.3.4), DigiTFactory.Libraries.Testing (0.3.0), Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 205 - "SomaticSeriesStaleSkipTests.Build"
Cohesion: 0.50
Nodes (3): SomaticSeriesStaleSkipTests, FakeReadRepo, FakeReadStore

### Community 206 - "Query API: Журнал интимной активности (Journal)"
Cohesion: 0.29
Nodes (6): JournalView, Query API: Журнал интимной активности (Journal), RecordDetailView, Response DTO, Запросы (чтение), Потребители

### Community 207 - "BC-Journal — микросервис `journal`"
Cohesion: 0.29
Nodes (6): BC-Journal — микросервис `journal`, Command API (`/api/v1/journal`) — визард, Query API (читает Read Store, не Event Store), Агрегат Record, Сборка и тесты, Связь с артефактами

### Community 208 - "IPartnerRoot"
Cohesion: 0.38
Nodes (3): IPartnerRoot, Name, PartnerRoot

### Community 209 - "Portability.InternalContracts"
Cohesion: 0.29
Nodes (5): Portability.InternalContracts, net10.0, DigiTFactory.Libraries.SeedWorks (1.0.0), MessagePack (2.5.307), Microsoft.NET.Sdk

### Community 210 - "HttpActorProvider"
Cohesion: 0.29
Nodes (4): HttpActorProvider, ClientId, Portability.Api, Portability.Application

### Community 211 - "Portability.Application"
Cohesion: 0.29
Nodes (7): Portability.Application, net10.0, DigiTFactory.Libraries.Analyzers.Application (0.2.1), DigiTFactory.Libraries.SeedWorks (1.0.0), MediatR (12.4.1), MessagePack (2.5.307), Microsoft.NET.Sdk

### Community 212 - "ApiProbe.csproj"
Cohesion: 0.29
Nodes (6): net8.0, DigiTFactory.Libraries.CommandRepository.Postgres (0.4.1), DigiTFactory.Libraries.EventBus.InMemory (0.2.0), DigiTFactory.Libraries.ReadRepository.Postgres (0.1.2), DigiTFactory.Libraries.SeedWorks (0.10.2), Microsoft.NET.Sdk

### Community 213 - "ApiGateway.ApiTests.csproj"
Cohesion: 0.33
Nodes (5): net10.0, Microsoft.NET.Test.Sdk (18.12.0), xunit (2.9.3), xunit.runner.visualstudio (2.8.2), Microsoft.NET.Sdk

### Community 214 - "BC-Analytics — микросервис `analytics`"
Cohesion: 0.33
Nodes (5): BC-Analytics — микросервис `analytics`, Query API (`/api/v1/analytics`), Проекции (read models), Сборка и тесты, Связь с артефактами

### Community 215 - "BC-AppleHealthGateway — микросервис `apple-health-gateway`"
Cohesion: 0.33
Nodes (5): BC-AppleHealthGateway — микросервис `apple-health-gateway`, Command / Query API (`/api/v1/apple-health-gateway`), Агрегат AppleImport, Сборка и тесты, Связь с артефактами

### Community 216 - "BC-Catalog — микросервис `catalog`"
Cohesion: 0.33
Nodes (5): BC-Catalog — микросервис `catalog`, Command / Query API (`/api/v1/catalog`), Агрегат CatalogItem, Сборка и тесты, Связь с артефактами

### Community 217 - "BC-DailyMetrics — микросервис `daily-metrics`"
Cohesion: 0.33
Nodes (5): BC-DailyMetrics — микросервис `daily-metrics`, Command / Query API (`/api/v1/daily-metrics`), Агрегат DailyMetrics, Сборка и тесты, Связь с артефактами

### Community 218 - "BC-GarminGateway — микросервис `garmin-gateway`"
Cohesion: 0.33
Nodes (5): BC-GarminGateway — микросервис `garmin-gateway`, Command / Query API (`/api/v1/garmin-gateway`), Агрегат GarminSync, Сборка и тесты, Связь с артефактами

### Community 219 - "Command API: Журнал интимной активности (Journal)"
Cohesion: 0.33
Nodes (5): Command API: Журнал интимной активности (Journal), Request DTO (RecordDraft), Команды (по экранам визарда) → события, Фабрики (два источника записи), Цепочка корреляции имён

### Community 220 - "Materialized Views: Журнал интимной активности (Journal)"
Cohesion: 0.33
Nodes (5): Materialized Views: Журнал интимной активности (Journal), Store: records, Индексы, Проекционные правила (событие → действие), Проекция (ReadModel)

### Community 221 - "BC-Partners — микросервис `partners`"
Cohesion: 0.33
Nodes (5): BC-Partners — микросервис `partners`, Command / Query API (`/api/v1/partners`), Агрегат Partner, Сборка и тесты, Связь с артефактами

### Community 222 - "GenderEnumSpecification"
Cohesion: 0.47
Nodes (3): GenderEnumSpecification, DomainResult, Reason

### Community 223 - "BC-Portability — микросервис `portability`"
Cohesion: 0.33
Nodes (5): BC-Portability — микросервис `portability`, Command / Query API (`/api/v1/portability`), CSV (Published Language), Сборка и тесты, Связь с артефактами

### Community 224 - "Portability.Domain"
Cohesion: 0.33
Nodes (6): Portability.Domain, net10.0, DigiTFactory.Libraries.Analyzers.Domain (0.8.2), DigiTFactory.Libraries.SeedWorks (1.0.0), MessagePack (2.5.307), Microsoft.NET.Sdk

### Community 225 - "BC-Privacy — микросервис `privacy`"
Cohesion: 0.33
Nodes (5): BC-Privacy — микросервис `privacy`, Command / Query API (`/api/v1/privacy`), Агрегат PinCredential, Сборка и тесты, Связь с артефактами

### Community 226 - "BC-SomaticSeries — микросервис `somatic-series`"
Cohesion: 0.33
Nodes (5): BC-SomaticSeries — микросервис `somatic-series`, Command / Query API (`/api/v1/somatic-series`), Агрегат SomaticPoint, Сборка и тесты, Связь с артефактами

### Community 227 - "HttpActorProvider"
Cohesion: 0.33
Nodes (4): HttpActorProvider, ClientId, IActorProvider, ClientId

### Community 229 - "HttpActorProvider"
Cohesion: 0.40
Nodes (3): HttpActorProvider, ClientId, Journal.Api

## Knowledge Gaps
- **1713 isolated node(s):** `net10.0`, `Microsoft.NET.Test.Sdk (18.12.0)`, `xunit (2.9.3)`, `xunit.runner.visualstudio (2.8.2)`, `Microsoft.NET.Sdk` (+1708 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 2395 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **46 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `XDiary.Contracts` connect `XDiary.Contracts` to `AggregateResult`, `microsoft_entityframeworkcore`, `microsoft_extensions_dependencyinjection`, `xunit`, `digitfactory_libraries_seedworks_tacticalpatterns`, `Analytics.Api.Precompute`, `mediatr`, `ChangePinHandler.Handle`, `Catalog.Domain`, `MetricsExtensions.cs`, `SomaticSeries.Domain`, `DailyMetrics.Domain.Abstraction`, `Privacy.Domain`, `AppleHealthGateway.Domain.Abstraction`, `digitfactory_libraries_seedworks_invariants`, `RequestErrorMiddleware`, `ClientReadModelEndToEndTests.Register_Then_Read_FromDb`, `OutboxDbContext`, `PrivacyWebApplicationFactory`?**
  _High betweenness centrality (0.022) - this node is a cross-community bridge._
- **What connects `net10.0`, `Microsoft.NET.Test.Sdk (18.12.0)`, `xunit (2.9.3)` to the rest of the system?**
  _1713 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `IObserver` be split into smaller, more focused modules?**
  _Cohesion score 0.0218507305515335 - nodes in this community are weakly interconnected._
- **Why does `Aggregate` connect `Aggregate` to `Guid`, `digitfactory_libraries_seedworks_invariants`, `IGarminGatewayAnemicModel`, `IValueObject`, `MethodInfo`, `ICredentials`, `Notifier`, `AnemicModel`?**
  _High betweenness centrality (0.015) - this node is a cross-community bridge._
- **Should `Guid` be split into smaller, more focused modules?**
  _Cohesion score 0.0231023102310231 - nodes in this community are weakly interconnected._
- **Why does `AnemicModel` connect `AnemicModel` to `Guid`, `AppleHealthGateway.Domain.Abstraction`, `IValueObject`, `IReadOnlyList`, `Task`, `IAppleHealthGatewayAnemicModel`, `AppleHealthGatewayProjection.ApplyVos`, `AppleImportReadModel`, `IServiceScopeFactory`?**
  _High betweenness centrality (0.014) - this node is a cross-community bridge._
- **Should `AggregateResult` be split into smaller, more focused modules?**
  _Cohesion score 0.038468863073700246 - nodes in this community are weakly interconnected._