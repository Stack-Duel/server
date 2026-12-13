using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.Authorization.Rbac.ValueObjects;
using StackDuel.Domain.FeatureFlags;
using StackDuel.Domain.FeatureFlags.Entities;

namespace StackDuel.Application.Commands.FeatureFlags.RemoveFeatureFlagUserOverride;

internal sealed class RemoveFeatureFlagUserOverrideHandler(
    IFeatureFlagWriteRepository writeRepository
) : ICommandHandler<RemoveFeatureFlagUserOverrideCommand>
{
    public async Task<Result> Handle(
        RemoveFeatureFlagUserOverrideCommand request,
        CancellationToken cancellationToken
    )
    {
        FeatureFlag? flag = await writeRepository.FindByIdAsync(request.FlagId, cancellationToken);

        if (flag is null)
            return Result.NotFound();

        flag.RemoveUserOverride(new UserId(request.UserId));
        await writeRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}