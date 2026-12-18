using Ardalis.Result;
using Moq;
using StackDuel.Application.Games;
using StackDuel.Application.Queries.Users.GetUserGameStats;
using StackDuel.Application.Users;
using StackDuel.Application.Users.Dtos;
using StackDuel.Domain.Games.Entities;

namespace StackDuel.Application.Tests.Queries.Users.GetUserGameStats;

public class GetUserGameStatsHandlerTests
{
    private Mock<IUserReadRepository> _userReadRepository = null!;
    private Mock<IUserStatsReadRepository> _userStatsReadRepository = null!;
    private Mock<IGameReadRepository> _gameReadRepository = null!;
    private GetUserGameStatsHandler _handler = null!;

    public GetUserGameStatsHandlerTests()
    {
        _userReadRepository = new Mock<IUserReadRepository>();
        _userStatsReadRepository = new Mock<IUserStatsReadRepository>();
        _gameReadRepository = new Mock<IGameReadRepository>();

        _handler = new GetUserGameStatsHandler(
            _userReadRepository.Object,
            _userStatsReadRepository.Object,
            _gameReadRepository.Object
        );
        _userStatsReadRepository
            .Setup(x => x.FindByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserStatsDto.Empty);

        _gameReadRepository
            .Setup(x => x.GetActiveGameModesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GameMode>)[]);
        _gameReadRepository
            .Setup(x => x.GetCompletedGamesForUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Game>)[]);
    }

    private static UserProfileDto CreateBaseProfile(Guid userId, bool isPrivate) =>
        new(userId, "alice", "bio", null, DateTime.UtcNow, isPrivate, false, null, null, null, null);

    [Fact]
    public async Task Handle_ProfileNotFound_ReturnsNotFound()
    {
        _userReadRepository
            .Setup(x => x.FindProfileByUsernameAsync("missing", It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserProfileDto?)null);

        Result<UserGameStatsDto> result = await _handler.Handle(
            new GetUserGameStatsQuery("missing", null),
            CancellationToken.None
        );

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Handle_PrivateProfile_NotOwner_ReturnsNullStatsWithoutFetchingGames()
    {
        var profile = CreateBaseProfile(Guid.NewGuid(), isPrivate: true);
        _userReadRepository
            .Setup(x => x.FindProfileByUsernameAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);

        Result<UserGameStatsDto> result = await _handler.Handle(
            new GetUserGameStatsQuery("alice", Guid.NewGuid()),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsOwnProfile);
        Assert.Null(result.Value.GameModeStats);
        _gameReadRepository.Verify(
            x => x.GetCompletedGamesForUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Handle_PublicProfile_ReturnsGameModeStats()
    {
        var userId = Guid.NewGuid();
        var profile = CreateBaseProfile(userId, isPrivate: false);
        UserStatsDto aggregateStats = new(12, 3, 2, 4, 6, new DateOnly(2026, 12, 1), 8, 5, 2, 1, 2, 3, 1);
        var mode = new GameMode("duel", "Duel", "Head to head", true, 2, 2, Guid.NewGuid());
        var game = new Game(mode.Id, Guid.NewGuid(), [Guid.NewGuid()], [userId, Guid.NewGuid()], 600);
        game.Start();
        game.RecordProblemSolved(userId);
        game.Complete();

        _userReadRepository
            .Setup(x => x.FindProfileByUsernameAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(profile);
        _userStatsReadRepository
            .Setup(x => x.FindByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(aggregateStats);
        _gameReadRepository
            .Setup(x => x.GetActiveGameModesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<GameMode>)[mode]);
        _gameReadRepository
            .Setup(x => x.GetCompletedGamesForUserAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Game>)[game]);

        Result<UserGameStatsDto> result = await _handler.Handle(
            new GetUserGameStatsQuery("alice", userId),
            CancellationToken.None
        );

        Assert.Equal(1, result.Value.GameModeStats!.Single().GamesPlayed);
        Assert.Equal(aggregateStats, result.Value.Stats);
    }
}