using Ardalis.Result;
using FluentValidation;
using StackDuel.Application.Events;
using StackDuel.Domain.Users;
using StackDuel.Domain.Users.Entities;
using StackDuel.Domain.Users.Events;

namespace StackDuel.Application.Commands.Users.UpdateProfilePrivacy;

internal sealed partial class UpdateProfilePrivacyHandler(
    IUserWriteRepository userWriteRepository,
    IDomainEventDispatcher domainEventDispatcher
) : ICommandHandler<UpdateProfilePrivacyCommand>
{
    public async Task<Result> Handle(
        UpdateProfilePrivacyCommand request,
        CancellationToken cancellationToken
    )
    {
        User? user = await userWriteRepository.FindByIdAsync(request.UserId, cancellationToken);

        if (user is null)
            return Result.NotFound();

        user.SetPrivate(request.IsPrivate);
        await userWriteRepository.UpdateAsync(user, cancellationToken);

        await domainEventDispatcher.DispatchAsync(
            [new UserAccessContextChangedDomainEvent(user.Sub)],
            cancellationToken
        );

        return Result.Success();
    }
}