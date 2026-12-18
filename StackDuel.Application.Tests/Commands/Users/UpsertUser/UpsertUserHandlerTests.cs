using Ardalis.Result;
using Moq;
using StackDuel.Application.Events;
using StackDuel.Application.Services.Users;
using StackDuel.Application.Users.Dtos;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Users;
using StackDuel.Domain.Users.Entities;
using StackDuel.Domain.Users.Factories;
using StackDuel.Domain.Users.ValueObjects;
using UpsertUserCommand = StackDuel.Application.Commands.Users.UpsertUser.UpsertUserCommand;
using UpsertUserHandler = StackDuel.Application.Commands.Users.UpsertUser.UpsertUserHandler;
using UpsertUserValidator = StackDuel.Application.Commands.Users.UpsertUser.UpsertUserValidator;

namespace StackDuel.Application.Tests.Commands.Users.UpsertUser;

public class UpsertUserHandlerTests
{
    private const string ValidSub = "auth0|abc123";

    private Mock<IUserWriteRepository> _userRepository = null!;
    private Mock<IUsernameGeneratorService> _usernameGenerator = null!;
    private Mock<IDomainEventDispatcher> _domainEventDispatcher = null!;
    private UpsertUserHandler _handler = null!;

    public UpsertUserHandlerTests()
    {
        _userRepository = new Mock<IUserWriteRepository>();
        _usernameGenerator = new Mock<IUsernameGeneratorService>();
        _domainEventDispatcher = new Mock<IDomainEventDispatcher>();

        _userRepository
            .Setup(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new UpsertUserHandler(
            new UserFactory(),
            _usernameGenerator.Object,
            _userRepository.Object,
            _domainEventDispatcher.Object
        );
    }

    [Fact]
    public async Task Handle_SubAlreadyExists_UpdatesInsteadOfInserting()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null);
        Result result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        _userRepository.Verify(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        _userRepository.Verify(x => x.UpdateAsync(existingUser, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RequestedUsernameBelongsToAnotherUser_ReturnsInvalid()
    {
        var otherUser = new UserFactory().Create(new CreateUserParams("alice", "sub_other", null));
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        _userRepository
            .Setup(x => x.FindByUsername(It.IsAny<Username>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(otherUser);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null);
        Result result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _userRepository.Verify(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_NewUser_NoUsernameProvided_GeneratesUsername()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        _usernameGenerator.Setup(x => x.Generate()).Returns("generated_name42");

        var command = new UpsertUserCommand(ValidSub, null, null, null);
        Result result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        _userRepository.Verify(
            x =>
                x.TryAddBySubAsync(
                    It.Is<User>(u => u.Username.Value == "generated_name42"),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_NewUser_NoUsernameProvided_DoesNotCompleteSetup()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        _usernameGenerator.Setup(x => x.Generate()).Returns("generated_name42");

        User? createdUser = null;
        _userRepository
            .Setup(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) => createdUser = u)
            .ReturnsAsync(true);

        var command = new UpsertUserCommand(ValidSub, null, null, null);
        await _handler.Handle(command, CancellationToken.None);

        Assert.Null(createdUser!.SetupCompletedAt);
    }

    [Fact]
    public async Task Handle_NewUser_WithUsername_CompletesSetup()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        User? createdUser = null;
        _userRepository
            .Setup(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) => createdUser = u)
            .ReturnsAsync(true);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null);
        await _handler.Handle(command, CancellationToken.None);

        Assert.NotNull(createdUser!.SetupCompletedAt);
    }

    [Fact]
    public async Task Handle_NewUser_DispatchesDomainEvents()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null);
        await _handler.Handle(command, CancellationToken.None);

        _domainEventDispatcher.Verify(
            x => x.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_NewUser_WithLanguageIds_SetsLanguagePreferences()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var languageIds = new List<Guid> { Guid.NewGuid(), Guid.NewGuid() };
        var command = new UpsertUserCommand(ValidSub, "alice", null, null, languageIds);
        await _handler.Handle(command, CancellationToken.None);

        _userRepository.Verify(
            x => x.SetLanguagePreferencesAsync(It.IsAny<Guid>(), languageIds, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_NewUser_WithTenant_SetsTenant()
    {
        _userRepository.Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        User? createdUser = null;
        _userRepository
            .Setup(x => x.TryAddBySubAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) => createdUser = u)
            .ReturnsAsync(true);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null, Tenant: "stackduel");
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("stackduel", createdUser!.Tenant);
    }

    [Fact]
    public async Task Handle_ExistingUser_DoesNotOverwriteTenant()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null, "stackduel"));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null, Tenant: "some-other-tenant");
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("stackduel", existingUser.Tenant);
    }

    [Fact]
    public async Task Handle_ExistingUser_ChangesUsername()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, "alice", null, null);
        Result result = await _handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("alice", existingUser.Username.Value);
    }

    [Fact]
    public async Task Handle_ExistingUser_UsernameChangeWithinCooldown_ReturnsInvalid()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        existingUser.ChangeUsername(new Domain.Users.ValueObjects.Username("charlie"));

        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, "dave", null, null);
        Result result = await _handler.Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _userRepository.Verify(x => x.UpdateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingUser_UpdatesBioAndImageUrl()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(
            ValidSub,
            null,
            "https://example.com/avatar.png",
            "Competitive programmer."
        );
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("Competitive programmer.", existingUser.Bio!.Value);
        Assert.Equal("https://example.com/avatar.png", existingUser.ImageUrl!.Value);
        _userRepository.Verify(x => x.UpdateAsync(existingUser, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingUser_NullBioOnUpsert_DoesNotClearBio()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        existingUser.UpdateBio(new Domain.Users.ValueObjects.Bio("Competitive programmer."));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, null, null, null);
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("Competitive programmer.", existingUser.Bio!.Value);
    }

    [Fact]
    public async Task Handle_ExistingUser_EmptyBioOnUpsert_ClearsBio()
    {
        var existingUser = new UserFactory().Create(new CreateUserParams("bob", ValidSub, null));
        existingUser.UpdateBio(new Domain.Users.ValueObjects.Bio("Competitive programmer."));
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, null, null, "");
        await _handler.Handle(command, CancellationToken.None);

        Assert.Null(existingUser.Bio);
    }

    [Fact]
    public async Task Handle_ExistingUser_WithImageUrl_NullImageUrlOnUpsert_DoesNotClearImage()
    {
        var existingUser = new UserFactory().Create(
            new CreateUserParams("bob", ValidSub, "https://example.com/avatar.png")
        );
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, null, null, null);
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("https://example.com/avatar.png", existingUser.ImageUrl!.Value);
    }

    [Fact]
    public async Task Handle_ExistingUser_WithImageUrl_DifferentImageUrlOnUpsert_DoesNotOverwriteImage()
    {
        var existingUser = new UserFactory().Create(
            new CreateUserParams("bob", ValidSub, "https://example.com/avatar.png")
        );
        _userRepository
            .Setup(x => x.FindBySubAsync(ValidSub, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        var command = new UpsertUserCommand(ValidSub, null, "https://example.com/other.png", null);
        await _handler.Handle(command, CancellationToken.None);

        Assert.Equal("https://example.com/avatar.png", existingUser.ImageUrl!.Value);
    }

    [Fact]
    public async Task Handle_InvalidCommand_ReturnsValidationErrorAndDoesNotTouchRepository()
    {
        var command = new UpsertUserCommand(ValidSub, null, null, new string('a', 1000));

        Result result = await ValidationTestHelper.Handle(
            command,
            new UpsertUserValidator(),
            () => _handler.Handle(command, CancellationToken.None)
        );

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _userRepository.Verify(x => x.FindBySubAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}