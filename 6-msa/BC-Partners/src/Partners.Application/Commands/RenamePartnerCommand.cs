namespace Partners.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Partners.Domain;
using Partners.Domain.Abstraction;

public sealed record RenamePartnerCommand(Guid AggregateId, string Name) : IRequest<AggregateResult<IPartners, IPartnerAnemicModel>>;
