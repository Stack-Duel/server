namespace StackDuel.Application.Submissions.Dtos;

public sealed record CreateSubmissionCustomTestCaseDto(IReadOnlyCollection<string> Inputs);

public sealed record CreateSubmissionFileDto(string Path, string Content);