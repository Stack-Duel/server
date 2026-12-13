using StackDuel.Application.Commands.Campaigns.AddCampaignModule;
using StackDuel.Application.Commands.Campaigns.AddCampaignUnit;
using StackDuel.Application.Commands.Campaigns.ArchiveCampaign;
using StackDuel.Application.Commands.Campaigns.CompleteUnit;
using StackDuel.Application.Commands.Campaigns.CreateCampaign;
using StackDuel.Application.Commands.Campaigns.EnrollInCampaign;
using StackDuel.Application.Commands.Campaigns.PublishCampaign;
using StackDuel.Application.Commands.Campaigns.SetCampaignPrerequisites;
using StackDuel.Application.Commands.Campaigns.SetUnitProblems;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignDetails;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignModule;
using StackDuel.Application.Commands.Campaigns.UpdateCampaignUnit;
using StackDuel.Domain.Campaigns.Enums;

namespace StackDuel.Application.Tests.Commands.Campaigns;

public class CreateCampaignValidatorTests
{
    private readonly CreateCampaignValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        var command = new CreateCampaignCommand("Arrays", "Learn arrays.", CampaignDifficulty.Beginner);

        Assert.True(_validator.Validate(command).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_BlankTitle_Fails(string title)
    {
        var command = new CreateCampaignCommand(title, "Learn arrays.", CampaignDifficulty.Beginner);

        Assert.False(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_TitleOverTwoHundredCharacters_Fails()
    {
        var command = new CreateCampaignCommand(new string('a', 201), "Learn arrays.", CampaignDifficulty.Beginner);

        Assert.False(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_NullDescription_Fails()
    {
        var command = new CreateCampaignCommand("Arrays", null!, CampaignDifficulty.Beginner);

        Assert.False(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_DescriptionOverFourThousandCharacters_Fails()
    {
        var command = new CreateCampaignCommand("Arrays", new string('a', 4001), CampaignDifficulty.Beginner);

        Assert.False(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_DifficultyOutsideTheEnum_Fails()
    {
        var command = new CreateCampaignCommand("Arrays", "Learn arrays.", (CampaignDifficulty)999);

        Assert.False(_validator.Validate(command).IsValid);
    }
}

public class PublishCampaignValidatorTests
{
    private readonly PublishCampaignValidator _validator = new();

    [Fact]
    public void Validate_CampaignId_Passes()
    {
        Assert.True(_validator.Validate(new PublishCampaignCommand(Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyCampaignId_Fails()
    {
        Assert.False(_validator.Validate(new PublishCampaignCommand(Guid.Empty)).IsValid);
    }
}

public class ArchiveCampaignValidatorTests
{
    private readonly ArchiveCampaignValidator _validator = new();

    [Fact]
    public void Validate_CampaignId_Passes()
    {
        Assert.True(_validator.Validate(new ArchiveCampaignCommand(Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyCampaignId_Fails()
    {
        Assert.False(_validator.Validate(new ArchiveCampaignCommand(Guid.Empty)).IsValid);
    }
}

public class UpdateCampaignDetailsValidatorTests
{
    private readonly UpdateCampaignDetailsValidator _validator = new();

    private static UpdateCampaignDetailsCommand Command(
        Guid? campaignId = null,
        string title = "Arrays",
        string description = "Learn arrays.",
        CampaignDifficulty difficulty = CampaignDifficulty.Beginner,
        string? iconKey = null
    ) => new(campaignId ?? Guid.NewGuid(), title, description, difficulty, iconKey);

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(Command()).IsValid);
    }

    [Fact]
    public void Validate_EmptyCampaignId_Fails()
    {
        Assert.False(_validator.Validate(Command(campaignId: Guid.Empty)).IsValid);
    }

    [Fact]
    public void Validate_BlankTitle_Fails()
    {
        Assert.False(_validator.Validate(Command(title: "")).IsValid);
    }

    [Fact]
    public void Validate_IconKeyOverTwoHundredCharacters_Fails()
    {
        Assert.False(_validator.Validate(Command(iconKey: new string('a', 201))).IsValid);
    }
}

public class AddCampaignModuleValidatorTests
{
    private readonly AddCampaignModuleValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(new AddCampaignModuleCommand(Guid.NewGuid(), "Basics", "Intro.")).IsValid);
    }

    [Fact]
    public void Validate_EmptyCampaignId_Fails()
    {
        Assert.False(_validator.Validate(new AddCampaignModuleCommand(Guid.Empty, "Basics", "Intro.")).IsValid);
    }

    [Fact]
    public void Validate_BlankTitle_Fails()
    {
        Assert.False(_validator.Validate(new AddCampaignModuleCommand(Guid.NewGuid(), "", "Intro.")).IsValid);
    }
}

public class AddCampaignUnitValidatorTests
{
    private readonly AddCampaignUnitValidator _validator = new();

    private static AddCampaignUnitCommand Command(
        Guid? campaignId = null,
        Guid? moduleId = null,
        string title = "Lesson one",
        string content = "Body.",
        UnitType unitType = UnitType.Lesson,
        int estimatedMinutes = 10
    ) => new(campaignId ?? Guid.NewGuid(), moduleId ?? Guid.NewGuid(), title, content, unitType, estimatedMinutes);

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(Command()).IsValid);
    }

    [Fact]
    public void Validate_EmptyModuleId_Fails()
    {
        Assert.False(_validator.Validate(Command(moduleId: Guid.Empty)).IsValid);
    }

    [Fact]
    public void Validate_NegativeEstimatedMinutes_Fails()
    {
        Assert.False(_validator.Validate(Command(estimatedMinutes: -1)).IsValid);
    }

    [Fact]
    public void Validate_UnitTypeOutsideTheEnum_Fails()
    {
        Assert.False(_validator.Validate(Command(unitType: (UnitType)999)).IsValid);
    }
}

public class UpdateCampaignModuleValidatorTests
{
    private readonly UpdateCampaignModuleValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        var command = new UpdateCampaignModuleCommand(Guid.NewGuid(), Guid.NewGuid(), "Basics", "Intro.");

        Assert.True(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_BlankTitle_Fails()
    {
        var command = new UpdateCampaignModuleCommand(Guid.NewGuid(), Guid.NewGuid(), "", "Intro.");

        Assert.False(_validator.Validate(command).IsValid);
    }
}

public class UpdateCampaignUnitValidatorTests
{
    private readonly UpdateCampaignUnitValidator _validator = new();

    private static UpdateCampaignUnitCommand Command(int estimatedMinutes = 10) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Lesson one", "Body.", UnitType.Lesson, estimatedMinutes);

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(Command()).IsValid);
    }

    [Fact]
    public void Validate_NegativeEstimatedMinutes_Fails()
    {
        Assert.False(_validator.Validate(Command(estimatedMinutes: -1)).IsValid);
    }
}

public class SetCampaignPrerequisitesValidatorTests
{
    private readonly SetCampaignPrerequisitesValidator _validator = new();

    [Fact]
    public void Validate_EmptyListIsAllowed()
    {
        Assert.True(_validator.Validate(new SetCampaignPrerequisitesCommand(Guid.NewGuid(), [])).IsValid);
    }

    [Fact]
    public void Validate_NullList_Fails()
    {
        Assert.False(_validator.Validate(new SetCampaignPrerequisitesCommand(Guid.NewGuid(), null!)).IsValid);
    }
}

public class SetUnitProblemsValidatorTests
{
    private readonly SetUnitProblemsValidator _validator = new();

    [Fact]
    public void Validate_EmptyListIsAllowed()
    {
        var command = new SetUnitProblemsCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), []);

        Assert.True(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void Validate_NullProblemList_Fails()
    {
        var command = new SetUnitProblemsCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null!);

        Assert.False(_validator.Validate(command).IsValid);
    }
}

public class EnrollInCampaignValidatorTests
{
    private readonly EnrollInCampaignValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(new EnrollInCampaignCommand(Guid.NewGuid(), Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyCampaignId_Fails()
    {
        Assert.False(_validator.Validate(new EnrollInCampaignCommand(Guid.Empty, Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyUserId_Fails()
    {
        Assert.False(_validator.Validate(new EnrollInCampaignCommand(Guid.NewGuid(), Guid.Empty)).IsValid);
    }
}

public class CompleteUnitValidatorTests
{
    private readonly CompleteUnitValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        Assert.True(_validator.Validate(new CompleteUnitCommand(Guid.NewGuid(), Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyUnitId_Fails()
    {
        Assert.False(_validator.Validate(new CompleteUnitCommand(Guid.Empty, Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void Validate_EmptyUserId_Fails()
    {
        Assert.False(_validator.Validate(new CompleteUnitCommand(Guid.NewGuid(), Guid.Empty)).IsValid);
    }
}