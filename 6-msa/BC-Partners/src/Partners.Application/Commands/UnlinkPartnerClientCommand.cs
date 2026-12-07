namespace Partners.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Partners.Domain;
using Partners.Domain.Abstraction;

public sealed record UnlinkPartnerClientCommand(Guid AggregateId) : IRequest<AggregateResult<IPartners, IPartnerAnemicModel>>;
