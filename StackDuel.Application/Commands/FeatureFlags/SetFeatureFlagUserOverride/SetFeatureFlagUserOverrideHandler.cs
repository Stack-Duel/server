using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.Authorization.Rbac.ValueObjects;
using StackDuel.Domain.FeatureFlags;
using StackDuel.Domain.FeatureFlags.Entities;

namespace StackDuel.Application.Commands.FeatureFlags.SetFeatureFlagUserOverride;

internal sealed class SetFeatureFlagUserOverrideHandler(
    IFeatureFlagWriteRepository writeRepository
) : ICommandHandler<SetFeatureFlagUserOverrideCommand>
{
    public async Task<Result> Handle(
        SetFeatureFlagUserOverrideCommand request,
        CancellationToken cancellationToken
    )
    {
        FeatureFlag? flag = await writeRepository.FindByIdAsync(request.FlagId, cancellationToken);

        if (flag is null)
            return Result.NotFound();

        flag.SetUserOverride(new UserId(request.UserId), request.Effect);
        await writeRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}