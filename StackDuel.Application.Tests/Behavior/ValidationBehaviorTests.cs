using Ardalis.Result;
using FluentValidation;
using MediatR;
using StackDuel.Application.Behaviors;

namespace StackDuel.Application.Tests.Behavior;

public class ValidationBehaviorTests
{
    private sealed record Payload(string Name, int Count) : IRequest<Result<string>>;

    private sealed record UnitPayload(string Name) : IRequest<Result>;

    private sealed class PayloadValidator : AbstractValidator<Payload>
    {
        public PayloadValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
            RuleFor(x => x.Count).GreaterThan(0).WithMessage("Count must be positive.");
        }
    }

    private sealed class UnitPayloadValidator : AbstractValidator<UnitPayload>
    {
        public UnitPayloadValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
        }
    }

    private sealed class SecondPayloadValidator : AbstractValidator<Payload>
    {
        public SecondPayloadValidator()
        {
            RuleFor(x => x.Name).MaximumLength(3).WithMessage("Name is too long.");
        }
    }

    [Fact]
    public async Task Handle_NoValidatorsRegistered_CallsNext()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>([]);

        Result<string> result = await Invoke(behavior, new Payload("", -1));

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("handled", result.Value);
    }

    [Fact]
    public async Task Handle_ValidRequest_CallsNext()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>([new PayloadValidator()]);

        Result<string> result = await Invoke(behavior, new Payload("ok", 1));

        Assert.Equal(ResultStatus.Ok, result.Status);
    }

    [Fact]
    public async Task Handle_InvalidRequest_DoesNotCallNext()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>([new PayloadValidator()]);
        bool nextWasCalled = false;

        await behavior.Handle(
            new Payload("", 0),
            _ =>
            {
                nextWasCalled = true;
                return Task.FromResult(Result<string>.Success("handled"));
            },
            CancellationToken.None
        );

        Assert.False(nextWasCalled);
    }

    [Fact]
    public async Task Handle_InvalidRequest_ReportsEveryBrokenRule()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>([new PayloadValidator()]);

        Result<string> result = await Invoke(behavior, new Payload("", 0));

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(2, result.ValidationErrors.Count());
        Assert.Contains(result.ValidationErrors, error => error.ErrorMessage == "Name is required.");
        Assert.Contains(result.ValidationErrors, error => error.ErrorMessage == "Count must be positive.");
    }

    [Fact]
    public async Task Handle_InvalidRequest_UsesThePropertyNameAsTheIdentifier()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>([new PayloadValidator()]);

        Result<string> result = await Invoke(behavior, new Payload("", 1));

        Assert.Equal("Name", Assert.Single(result.ValidationErrors).Identifier);
    }

    [Fact]
    public async Task Handle_SeveralValidatorsForOneRequest_AggregatesTheirErrors()
    {
        var behavior = new ValidationBehavior<Payload, Result<string>>(
            [new PayloadValidator(), new SecondPayloadValidator()]
        );

        Result<string> result = await Invoke(behavior, new Payload("far too long", 0));

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, error => error.ErrorMessage == "Count must be positive.");
        Assert.Contains(result.ValidationErrors, error => error.ErrorMessage == "Name is too long.");
    }

    [Fact]
    public async Task Handle_NonGenericResult_InvalidRequest_ShortCircuits()
    {
        var behavior = new ValidationBehavior<UnitPayload, Result>([new UnitPayloadValidator()]);

        Result result = await behavior.Handle(
            new UnitPayload(""),
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal("Name is required.", Assert.Single(result.ValidationErrors).ErrorMessage);
    }

    [Fact]
    public async Task Handle_NonGenericResult_ValidRequest_CallsNext()
    {
        var behavior = new ValidationBehavior<UnitPayload, Result>([new UnitPayloadValidator()]);

        Result result = await behavior.Handle(
            new UnitPayload("ok"),
            _ => Task.FromResult(Result.Success()),
            CancellationToken.None
        );

        Assert.Equal(ResultStatus.Ok, result.Status);
    }

    private static Task<Result<string>> Invoke(ValidationBehavior<Payload, Result<string>> behavior, Payload payload) =>
        behavior.Handle(payload, _ => Task.FromResult(Result<string>.Success("handled")), CancellationToken.None);
}