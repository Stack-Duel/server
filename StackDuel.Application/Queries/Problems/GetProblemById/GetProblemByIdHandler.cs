using Ardalis.Result;
using StackDuel.Application.Languages;
using StackDuel.Application.Problems;
using StackDuel.Application.Problems.Dtos;
using StackDuel.Domain.Problems.Entities;

namespace StackDuel.Application.Queries.Problems.GetProblemById;

internal sealed class GetProblemByIdHandler(
    IProblemReadRepository problemReadRepository,
    ILanguageReadRepository languageReadRepository
) : IQueryHandler<GetProblemByIdQuery, ProblemWithSetupsDto>
{
    public async Task<Result<ProblemWithSetupsDto>> Handle(
        GetProblemByIdQuery request,
        CancellationToken cancellationToken
    )
    {
        Problem? problem = await ResolveProblemAsync(request, cancellationToken);

        if (problem is null)
        {
            return Result.NotFound();
        }

        var languages = await languageReadRepository.FindLanguagesByVersionId(
            problem.AvailableLanguageVersionIds(),
            cancellationToken
        );

        var publicTestCases =
            problem
                .ActiveSetups().FirstOrDefault()
                ?.PublicTestSuites()
                .SelectMany(suite => suite.TestCases)
                .Select(tc => new PublicTestCaseDto(
                    tc.Name,
                    tc.Description,
                    tc.Inputs.Select(i => new PublicTestCaseInputDto(i.Value, i.ValueType)),
                    tc.ExpectedOutputs.Select(o => new PublicTestCaseExpectedOutputDto(o.Value, o.ValueType))
                ))
            ?? [];

        return Result.Success(
            new ProblemWithSetupsDto(
                Id: problem.Id,
                Slug: problem.Slug,
                Title: problem.Title,
                DifficultyTier: problem.Difficulty.Tier,
                Question: problem.Question,
                Constraints: ProblemConstraintDescriptions.For(problem.GenerationSpec),
                AvailableLanguages: languages.Select(language => new ProblemSetupLanguageDto(
                    language.Id,
                    language.Name,
                    Versions: language.Versions.Select(version => new ProblemSetupLanguageVersionDto(
                        version.Id,
                        version.Version
                    ))
                )),
                PublicTestCases: publicTestCases,
                Author: problem.CreatedBy is null
                    ? null
                    : new ProblemAuthorDto(problem.CreatedBy.Username.Value, problem.CreatedBy.ImageUrl?.Value),
                Tags: problem.Tags.Select(t => t.Name.Value)
            )
        );
    }

    private async Task<Problem?> ResolveProblemAsync(
        GetProblemByIdQuery request,
        CancellationToken cancellationToken
    )
    {
        Problem? problem = await problemReadRepository.FindByIdAsync(request.Id, cancellationToken);

        if (problem is not null)
            return problem;

        if (!request.GameId.HasValue || !request.RequestedByUserId.HasValue)
            return null;

        return await problemReadRepository.FindByIdForGameParticipantAsync(
            request.Id,
            request.GameId.Value,
            request.RequestedByUserId.Value,
            cancellationToken
        );
    }
}