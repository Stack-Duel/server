using Ardalis.Result;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackDuel.Application.Events;
using StackDuel.Application.Games;
using StackDuel.Application.Problems;
using StackDuel.Application.Submissions;
using StackDuel.Domain.Games;
using StackDuel.Domain.Games.Entities;
using StackDuel.Domain.Games.Enums;
using StackDuel.Domain.SeedWork;
using SubmitGameProblemCommand = StackDuel.Application.Commands.Games.SubmitGameProblem.SubmitGameProblemCommand;
using SubmitGameProblemHandler = StackDuel.Application.Commands.Games.SubmitGameProblem.SubmitGameProblemHandler;
using SubmitGameProblemValidator = StackDuel.Application.Commands.Games.SubmitGameProblem.SubmitGameProblemValidator;

namespace StackDuel.Application.Tests.Commands.Games.SubmitGameProblem;

public class SubmitGameProblemHandlerTests
{
    private Mock<IGameReadRepository> _gameReadRepository = null!;
    private Mock<IUnitOfWork> _unitOfWork = null!;
    private Mock<IGameRoundSubmissionWriteRepository> _gameRoundSubmissionWriteRepository = null!;
    private Mock<IProblemReadRepository> _problemReadRepository = null!;
    private Mock<IDomainEventDispatcher> _domainEventDispatcher = null!;
    private Mock<ISubmissionCreator> _submissionCreator = null!;
    private SubmitGameProblemHandler _handler = null!;

    public SubmitGameProblemHandlerTests()
    {
        _gameReadRepository = new Mock<IGameReadRepository>();
        _unitOfWork = new Mock<IUnitOfWork>();
        _gameRoundSubmissionWriteRepository = new Mock<IGameRoundSubmissionWriteRepository>();
        _problemReadRepository = new Mock<IProblemReadRepository>();
        _domainEventDispatcher = new Mock<IDomainEventDispatcher>();
        _submissionCreator = new Mock<ISubmissionCreator>();

        _problemReadRepository
            .Setup(x => x.GetProblemIdByProblemSetupIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid?)null);

        _gameReadRepository
            .Setup(x =>
                x.FindRoundIdByGameAndProblemAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(Guid.NewGuid());

        _handler = new SubmitGameProblemHandler(
            _gameReadRepository.Object,
            _unitOfWork.Object,
            _gameRoundSubmissionWriteRepository.Object,
            _problemReadRepository.Object,
            _domainEventDispatcher.Object,
            _submissionCreator.Object,
            NullLogger<SubmitGameProblemHandler>.Instance
        );
    }

    private void SetupMatchingProblemSetup(Guid problemId) =>
        _problemReadRepository
            .Setup(x => x.GetProblemIdByProblemSetupIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(problemId);

    private static SubmitGameProblemCommand CreateCommand(Guid gameId, Guid problemId, Guid requestedByUserId) =>
        new(gameId, problemId, Guid.NewGuid(), "print('hi')", requestedByUserId);

    private static void StartParticipantOnProblem(Game game, Guid userId, Guid problemId)
    {
        game.AppendRound(problemId);
        game.StartRoundFor(userId, problemId);
    }

    [Fact]
    public async Task Handle_InvalidCommand_ReturnsInvalidAndDoesNotTouchRepository()
    {
        var command = new SubmitGameProblemCommand(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "code", Guid.NewGuid());

        Result<Guid> result = await ValidationTestHelper.Handle(
            command,
            new SubmitGameProblemValidator(),
            () => _handler.Handle(command, CancellationToken.None)
        );

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _gameReadRepository.Verify(
            x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_GameNotFound_ReturnsNotFound()
    {
        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Game?)null);

        var command = CreateCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Handle_NotParticipant_ReturnsForbidden()
    {
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [Guid.NewGuid()], 600);
        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), Guid.NewGuid());
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Handle_GameNotRunning_ReturnsInvalid()
    {
        var userId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _submissionCreator.Verify(
            x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_ParticipantForfeited_ReturnsInvalid()
    {
        var forfeitedUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [forfeitedUserId, otherUserId], 600);
        game.Start();
        game.Forfeit(forfeitedUserId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), forfeitedUserId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(GameStatus.Running, game.Status);
    }

    [Fact]
    public async Task Handle_ParticipantFinishedProblems_ReturnsInvalid()
    {
        var finishedUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [finishedUserId, otherUserId], 600);
        game.Start();
        game.FinishProblemsFor(finishedUserId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), finishedUserId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Handle_RoundNotStarted_ReturnsInvalid()
    {
        var userId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Handle_ProblemDoesNotMatchCurrentSession_ReturnsInvalid()
    {
        var userId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, Guid.NewGuid());

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, Guid.NewGuid(), userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Handle_SubmissionCreationFails_ReturnsError()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _submissionCreator
            .Setup(x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Error("boom"));

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Error, result.Status);
        _gameRoundSubmissionWriteRepository.Verify(
            x => x.AddAsync(It.IsAny<GameRoundSubmission>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_Success_RecordsTheAttemptAgainstTheRound()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var submissionId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _submissionCreator
            .Setup(x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(submissionId));

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(submissionId, result.Value);

        _gameRoundSubmissionWriteRepository.Verify(
            x =>
                x.AddAsync(
                    It.Is<GameRoundSubmission>(roundSubmission => roundSubmission.SubmissionId == submissionId),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_Success_PassesGameIdToTheSubmissionCreator()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _submissionCreator
            .Setup(x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(Guid.NewGuid()));

        var command = CreateCommand(game.Id, problemId, userId);
        await _handler.Handle(command, CancellationToken.None);

        _submissionCreator.Verify(
            x =>
                x.CreateAsync(
                    It.Is<SubmissionCreationRequest>(request => request.GameId == game.Id),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_ProblemSetupBelongsToDifferentProblem_ReturnsInvalidAndDoesNotCreateSubmission()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(Guid.NewGuid());

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _submissionCreator.Verify(
            x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_ProblemSetupUnresolvable_ReturnsInvalidAndDoesNotCreateSubmission()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _submissionCreator.Verify(
            x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_Success_WritesGameRoundSubmissionWithResolvedFields()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var problemSetupId = Guid.NewGuid();
        var submissionId = Guid.NewGuid();
        var roundId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        GameRoundSubmission? captured = null;
        _gameRoundSubmissionWriteRepository
            .Setup(x => x.AddAsync(It.IsAny<GameRoundSubmission>(), It.IsAny<CancellationToken>()))
            .Callback<GameRoundSubmission, CancellationToken>((entity, _) => captured = entity)
            .Returns(Task.CompletedTask);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _gameReadRepository
            .Setup(x =>
                x.FindRoundIdByGameAndProblemAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(roundId);
        _submissionCreator
            .Setup(x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(submissionId));

        var command = new SubmitGameProblemCommand(game.Id, problemId, problemSetupId, "print('hi')", userId);
        await _handler.Handle(command, CancellationToken.None);

        _gameRoundSubmissionWriteRepository.Verify(
            x => x.AddAsync(It.IsAny<GameRoundSubmission>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
        Assert.NotNull(captured);
        Assert.Equal(roundId, captured!.RoundId);
        Assert.Equal(participant.Id, captured.ParticipantId);
        Assert.Equal(problemSetupId, captured.SetupId);
        Assert.Equal(submissionId, captured.SubmissionId);
        Assert.Equal(problemId, captured.ProblemId);
    }

    [Fact]
    public async Task Handle_RoundNotFound_ReturnsErrorAndDoesNotCreateSubmission()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _gameReadRepository
            .Setup(x =>
                x.FindRoundIdByGameAndProblemAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync((Guid?)null);

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Error, result.Status);
        _submissionCreator.Verify(
            x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_GameRoundSubmissionWriteThrows_ReturnsError()
    {
        var userId = Guid.NewGuid();
        var problemId = Guid.NewGuid();
        var submissionId = Guid.NewGuid();
        var game = new Game(Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], [userId], 600);
        game.Start();
        var participant = game.Participants.Single();
        StartParticipantOnProblem(game, userId, problemId);
        SetupMatchingProblemSetup(problemId);

        _gameReadRepository
            .Setup(x => x.FindGameByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(game);
        _submissionCreator
            .Setup(x => x.CreateAsync(It.IsAny<SubmissionCreationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<Guid>.Success(submissionId));
        _gameRoundSubmissionWriteRepository
            .Setup(x => x.AddAsync(It.IsAny<GameRoundSubmission>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var command = CreateCommand(game.Id, problemId, userId);
        Result<Guid> result = await _handler.Handle(command, CancellationToken.None);

        // The round-submission row is what CompleteProblemHandler reads to verify the submission,
        // so losing it means the participant could never complete the round — the submit has to fail.
        Assert.Equal(ResultStatus.Error, result.Status);
    }
}