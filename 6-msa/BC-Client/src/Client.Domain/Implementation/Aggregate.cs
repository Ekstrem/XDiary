namespace Client.Domain.Implementation;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using Client.Domain;
using Client.Domain.Abstraction;
using Client.Domain.Specifications;
using XDiary.Contracts;

internal sealed class Aggregate : IClientAggregate
{
    private const int OtpTtlMinutes = 5;

    public IClientAnemicModel Model { get; }

    private Aggregate(IClientAnemicModel model) => Model = model;

    public static Aggregate CreateInstance(IClientAnemicModel model) => new(model);

    public Guid Id => Model.Id;
    public long Version => Model.Version;
    public Guid CorrelationToken => Model.CorrelationToken;
    public string CommandName => Model.CommandName;
    public string SubjectName => Model.SubjectName;
    public IDictionary<string, IValueObject> Invariants => Model.Invariants;
    public IDictionary<string, IValueObject> GetValueObjects() => Model.GetValueObjects();

    public IClientRoot Root => Model.Root;
    public string DisplayName => Model.DisplayName;
    public string Gender => Model.Gender;
    public string? PhotoUrl => Model.PhotoUrl;
    public string OtpCode => Model.OtpCode;
    public DateTime? OtpExpiresAt => Model.OtpExpiresAt;
    public int OtpAttempts => Model.OtpAttempts;
    public bool Verified => Model.Verified;

    /// <summary>Метаданные и версия кандидата приходят только из команды.</summary>
    private static IClientAnemicModel ForCommand(AnemicModel newModel, CommandToAggregate command)
        => newModel with
        {
            Version = command.Version,
            CommandName = command.CommandName,
            SubjectName = command.SubjectName,
            CorrelationToken = command.CorrelationToken
        };

    private AnemicModel Clone() => new AnemicModel
    {
        Id = Model.Id,
        Version = Model.Version,
        CorrelationToken = Model.CorrelationToken,
        Root = Model.Root,
        OtpCode = Model.OtpCode,
        OtpExpiresAt = Model.OtpExpiresAt,
        OtpAttempts = Model.OtpAttempts,
        DisplayName = Model.DisplayName,
        Gender = Model.Gender,
        PhotoUrl = Model.PhotoUrl,
        Verified = Model.Verified
    };

    public AggregateResult<IClients, IClientAnemicModel> Register(string phone, string otp, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = new AnemicModel
        {
            Id = Model.Id,
            Root = ClientRoot.CreateInstance(phone),
            OtpCode = otp,
            OtpExpiresAt = DateTime.UtcNow.AddMinutes(OtpTtlMinutes)
        };
        return AggregateOperation<IClients>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<PhoneRequiredSpecification>()
            .ToAggregateResult();
    }

    public AggregateResult<IClients, IClientAnemicModel> VerifyOtp(string code, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        // Verified в кандидате отражает результат сравнения; валидатор остаётся stateless.
        var anemic = Clone() with
        {
            Verified = Model.OtpCode == code,
            OtpCode = string.Empty,
            OtpExpiresAt = null,
            OtpAttempts = 0
        };
        return AggregateOperation<IClients>.Commit(Model, ForCommand(anemic, command))
            .ValidateCommand<OtpNotUsedValidator>()
            .ValidateCommand<OtpNotExpiredValidator>()
            .ValidateCommand<OtpAttemptsLimitValidator>()
            .ValidateCommand<OtpCodeMatchesValidator>()
            .WithoutStateAssertions();
    }

    public AggregateResult<IClients, IClientAnemicModel> RecordFailedAttempt(CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with { OtpAttempts = Model.OtpAttempts + 1 };
        return AggregateOperation<IClients>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }

    public AggregateResult<IClients, IClientAnemicModel> UpdateProfile(string displayName, string gender, string? photoUrl, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var normalizedGender = (gender ?? "").Trim().ToLowerInvariant();
        var anemic = Clone() with { DisplayName = displayName, Gender = normalizedGender, PhotoUrl = photoUrl };
        return AggregateOperation<IClients>.Commit(Model, ForCommand(anemic, command))
            .WithoutCommandValidation()
            .ValidateState<DisplayNameRequiredAssertion>()
            .ValidateState<ClientGenderAssertion>()
            .ToAggregateResult();
    }

    public AggregateResult<IClients, IClientAnemicModel> ReissueOtp(string otp, CommandToAggregate? command = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var anemic = Clone() with
        {
            OtpCode = otp,
            OtpExpiresAt = DateTime.UtcNow.AddMinutes(OtpTtlMinutes),
            OtpAttempts = 0
        };
        return AggregateOperation<IClients>.Commit(Model, ForCommand(anemic, command))
            .WithoutValidation();
    }
}
