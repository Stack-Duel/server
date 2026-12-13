using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.FeatureFlags;
using StackDuel.Domain.FeatureFlags.Entities;
using StackDuel.Domain.FeatureFlags.ValueObjects;

namespace StackDuel.Application.Commands.FeatureFlags.UpdateFeatureFlagRollout;

internal sealed class UpdateFeatureFlagRolloutHandler(
    IFeatureFlagWriteRepository writeRepository
) : ICommandHandler<UpdateFeatureFlagRolloutCommand>
{
    public async Task<Result> Handle(
        UpdateFeatureFlagRolloutCommand request,
        CancellationToken cancellationToken
    )
    {
        FeatureFlag? flag = await writeRepository.FindByIdAsync(request.FlagId, cancellationToken);

        if (flag is null)
            return Result.NotFound();

        flag.SetRolloutPercentage(new RolloutPercentage(request.RolloutPercentage));
        await writeRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}