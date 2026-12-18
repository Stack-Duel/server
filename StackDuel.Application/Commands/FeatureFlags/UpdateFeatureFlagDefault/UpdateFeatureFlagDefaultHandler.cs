using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.FeatureFlags;
using StackDuel.Domain.FeatureFlags.Entities;

namespace StackDuel.Application.Commands.FeatureFlags.UpdateFeatureFlagDefault;

internal sealed class UpdateFeatureFlagDefaultHandler(
    IFeatureFlagWriteRepository writeRepository
) : ICommandHandler<UpdateFeatureFlagDefaultCommand>
{
    public async Task<Result> Handle(
        UpdateFeatureFlagDefaultCommand request,
        CancellationToken cancellationToken
    )
    {
        FeatureFlag? flag = await writeRepository.FindByIdAsync(request.FlagId, cancellationToken);

        if (flag is null)
            return Result.NotFound();

        flag.SetDefaultEnabled(request.DefaultEnabled);
        await writeRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}