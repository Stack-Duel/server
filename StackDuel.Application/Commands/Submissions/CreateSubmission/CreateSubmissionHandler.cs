using Ardalis.Result;
using FluentValidation;
using StackDuel.Application.Submissions;

namespace StackDuel.Application.Commands.Submissions.CreateSubmission;

internal sealed class CreateSubmissionHandler(
    ISubmissionCreator submissionCreator
) : ICommandHandler<CreateSubmissionCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateSubmissionCommand request,
        CancellationToken cancellationToken
    ) =>
        await submissionCreator.CreateAsync(
            new SubmissionCreationRequest(
                request.ProblemSetupId,
                request.Type,
                request.Code,
                request.CreatedById,
                request.CustomTestCases,
                request.AdditionalFiles,
                request.GameId
            ),
            cancellationToken
        );
}