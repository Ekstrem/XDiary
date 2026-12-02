using Client.Domain.Abstraction;
using Client.Domain.Implementation;
using DigiTFactory.Libraries.SeedWorks.Result;
using XDiary.Contracts;
using Xunit;

namespace Client.Domain.Tests;

/// <summary>BE-144: базовые инварианты Client — регистрация, OTP и профиль.</summary>
public class ClientAggregateTests
{
    private static AnemicModel RegisteredModel(string code = "123456")
        => (AnemicModel)Aggregate.CreateInstance(new AnemicModel())
            .Register("+79000000000", code, AggregateTestCommands.Create("Register")).Model();

    [Fact]
    public void Register_WhenPhoneValid_ShouldSetOtpAndExpiry()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).Register("+79000000000", "123456", AggregateTestCommands.Create("Register"));

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal("123456", result.Model().OtpCode);
        Assert.NotNull(result.Model().OtpExpiresAt);
    }

    [Fact]
    public void Register_WhenCommandProvided_ShouldUseCommandMetadata()
    {
        var command = AggregateTestCommands.Create("Register");

        var result = Aggregate.CreateInstance(new AnemicModel()).Register("+79000000000", "123456", command);

        Assert.Equal(command.Version, result.Model().Version);
        Assert.Equal(command.CommandName, result.Model().CommandName);
        Assert.Equal(command.SubjectName, result.Model().SubjectName);
        Assert.Equal(command.CorrelationToken, result.Model().CorrelationToken);
    }

    [Fact]
    public void PhoneRequiredSpecification_WhenPhoneEmpty_ShouldFail()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).Register("", "123456", AggregateTestCommands.Create("Register"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void Register_WhenCommandMissing_ShouldFailFast()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Aggregate.CreateInstance(new AnemicModel()).Register("+79000000000", "123456"));
    }

    [Fact]
    public void VerifyOtp_WhenCodeCorrect_ShouldVerifyAndClearOtp()
    {
        var result = Aggregate.CreateInstance(RegisteredModel()).VerifyOtp("123456", AggregateTestCommands.Create("VerifyOtp"));

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.True(result.Model().Verified);
        Assert.Equal(string.Empty, result.Model().OtpCode);
        Assert.Null(result.Model().OtpExpiresAt);
    }

    [Fact]
    public void OtpNotUsedValidator_WhenCodeAlreadyUsed_ShouldFail()
    {
        var model = RegisteredModel() with { OtpCode = string.Empty };

        var result = Aggregate.CreateInstance(model).VerifyOtp(string.Empty, AggregateTestCommands.Create("VerifyOtp"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void OtpCodeMatchesValidator_WhenCodeWrong_ShouldFail()
    {
        var result = Aggregate.CreateInstance(RegisteredModel()).VerifyOtp("000000", AggregateTestCommands.Create("VerifyOtp"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void OtpNotExpiredValidator_WhenExpired_ShouldFail()
    {
        var model = RegisteredModel() with { OtpExpiresAt = DateTime.UtcNow.AddMinutes(-1) };

        var result = Aggregate.CreateInstance(model).VerifyOtp("123456", AggregateTestCommands.Create("VerifyOtp"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void OtpAttemptsLimitValidator_WhenAttemptsExceeded_ShouldFail()
    {
        var model = RegisteredModel() with { OtpAttempts = 5 };

        var result = Aggregate.CreateInstance(model).VerifyOtp("123456", AggregateTestCommands.Create("VerifyOtp"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void RecordFailedAttempt_WhenCalled_ShouldIncrementAttempts()
    {
        var result = Aggregate.CreateInstance(RegisteredModel()).RecordFailedAttempt(AggregateTestCommands.Create("RecordFailedAttempt"));

        Assert.Equal(1, result.Model().OtpAttempts);
    }

    [Fact]
    public void DisplayNameRequiredAssertion_WhenNameEmpty_ShouldFail()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).UpdateProfile("", "female", null, AggregateTestCommands.Create("UpdateProfile"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void ClientGenderAssertion_WhenGenderInvalid_ShouldFail()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).UpdateProfile("Alice", "other", null, AggregateTestCommands.Create("UpdateProfile"));

        Assert.NotEqual(DomainOperationResultEnum.Success, result.Result);
    }

    [Fact]
    public void UpdateProfile_WhenValid_ShouldNormalizeGender()
    {
        var result = Aggregate.CreateInstance(new AnemicModel()).UpdateProfile("Alice", "FEMALE", "photo", AggregateTestCommands.Create("UpdateProfile"));

        Assert.Equal(DomainOperationResultEnum.Success, result.Result);
        Assert.Equal("female", result.Model().Gender);
        Assert.Equal("Alice", result.Model().DisplayName);
    }
}
