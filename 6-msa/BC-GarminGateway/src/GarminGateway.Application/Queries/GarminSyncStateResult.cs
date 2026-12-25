namespace GarminGateway.Application.Queries;

using GarminGateway.InternalContracts;

/// <summary>Read-ответ state: подключение и последнее задание.</summary>
public sealed record GarminSyncStateResult(GarminSyncReadModel Sync, GarminSyncJobReadModel? Job);
