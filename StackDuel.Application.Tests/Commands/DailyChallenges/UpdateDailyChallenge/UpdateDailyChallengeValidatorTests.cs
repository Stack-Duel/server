using FluentValidation.Results;
using StackDuel.Application.Commands.DailyChallenges.UpdateDailyChallenge;

namespace StackDuel.Application.Tests.Commands.DailyChallenges.UpdateDailyChallenge;

public class UpdateDailyChallengeValidatorTests
{
    private readonly UpdateDailyChallengeValidator _validator = new();

    [Fact]
    public void Validate_DateIsToday_IsInvalid()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        ValidationResult result = _validator.Validate(new UpdateDailyChallengeCommand(today, Guid.NewGuid()));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UpdateDailyChallengeCommand.Date));
    }

    [Fact]
    public void Validate_DateIsInThePast_IsInvalid()
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        ValidationResult result = _validator.Validate(new UpdateDailyChallengeCommand(yesterday, Guid.NewGuid()));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UpdateDailyChallengeCommand.Date));
    }
}
