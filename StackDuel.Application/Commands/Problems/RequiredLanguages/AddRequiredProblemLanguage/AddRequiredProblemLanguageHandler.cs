using Ardalis.Result;
using FluentValidation;
using StackDuel.Domain.Problems.RequiredLanguages;
using StackDuel.Domain.Problems.RequiredLanguages.Entities;

namespace StackDuel.Application.Commands.Problems.RequiredLanguages.AddRequiredProblemLanguage;

internal sealed class AddRequiredProblemLanguageHandler(
    IRequiredProblemLanguageRepository repository
) : ICommandHandler<AddRequiredProblemLanguageCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        AddRequiredProblemLanguageCommand request,
        CancellationToken cancellationToken
    )
    {
        RequiredProblemLanguage? existing = await repository.FindByLanguageVersionIdAsync(
            request.LanguageVersionId,
            cancellationToken
        );

        if (existing is not null)
            return Result.Invalid(new ValidationError("LanguageVersionId", "This language is already required."));

        IReadOnlyList<RequiredProblemLanguage> all = await repository.GetAllOrderedAsync(cancellationToken);

        RequiredProblemLanguage required = RequiredProblemLanguage.Create(request.LanguageVersionId, all.Count);

        await repository.AddAsync(required, cancellationToken);

        return Result.Success(required.Id);
    }
}