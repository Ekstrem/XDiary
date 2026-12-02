namespace Journal.Api.Controllers;

public sealed record PartnersEventDto(Guid PartnerId, string? Name, Guid? ClientId, DateTime? DeletedAt);
