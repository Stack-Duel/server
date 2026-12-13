using FluentValidation;
using MediatR;
using StackDuel.Application.Behaviors;

namespace StackDuel.Application.Tests.Commands;

internal static class ValidationTestHelper
{
    public static Task<TResponse> Handle<TRequest, TResponse>(
        TRequest request,
        IValidator<TRequest> validator,
        Func<Task<TResponse>> next
    )
        where TRequest : IRequest<TResponse>
    {
        var behavior = new ValidationBehavior<TRequest, TResponse>([validator]);
        return behavior.Handle(request, _ => next(), CancellationToken.None);
    }
}
