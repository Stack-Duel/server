using Ardalis.Result;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace StackDuel.Application.Behaviors;

internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        IValidator<TRequest>[] applicable = [.. validators];

        if (applicable.Length == 0)
            return await next(cancellationToken);

        ValidationResult[] results = await Task.WhenAll(
            applicable.Select(validator => validator.ValidateAsync(request, cancellationToken))
        );

        List<ValidationError> errors = [.. results.SelectMany(result => result.Errors).Select(ToValidationError)];

        return errors.Count == 0 ? await next(cancellationToken) : Invalid(errors);
    }

    private static ValidationError ToValidationError(ValidationFailure failure)
    {
        string identifier = failure.FormattedMessagePlaceholderValues.TryGetValue(
            "PropertyName",
            out object? displayName
        )
            ? displayName?.ToString() ?? failure.PropertyName
            : failure.PropertyName;

        return new ValidationError(identifier, failure.ErrorMessage);
    }

    private static TResponse Invalid(List<ValidationError> errors)
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Invalid(errors);

        object invalid =
            InvalidFactory.Value.Invoke(null, [errors])
            ?? throw new InvalidOperationException($"Could not build an invalid {typeof(TResponse)}.");

        return (TResponse)invalid;
    }

    private static readonly Lazy<System.Reflection.MethodInfo> InvalidFactory = new(() =>
        typeof(Result<>)
            .MakeGenericType(typeof(TResponse).GetGenericArguments()[0])
            .GetMethod(nameof(Result.Invalid), [typeof(List<ValidationError>)])
        ?? throw new InvalidOperationException($"{typeof(TResponse)} has no Invalid(List<ValidationError>) factory.")
    );
}
