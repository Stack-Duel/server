using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.Authorization.Rbac.ValueObjects;
using StackDuel.Domain.FeatureFlags;
using StackDuel.Domain.FeatureFlags.Entities;

namespace StackDuel.Application.Commands.FeatureFlags.SetFeatureFlagGroupOverride;

internal sealed class SetFeatureFlagGroupOverrideHandler(
    IFeatureFlagWriteRepository writeRepository
) : ICommandHandler<SetFeatureFlagGroupOverrideCommand>
{
    public async Task<Result> Handle(
        SetFeatureFlagGroupOverrideCommand request,
        CancellationToken cancellationToken
    )
    {
        FeatureFlag? flag = await writeRepository.FindByIdAsync(request.FlagId, cancellationToken);

        if (flag is null)
            return Result.NotFound();

        flag.SetGroupOverride(new GroupId(request.GroupId), request.Effect);
        await writeRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}