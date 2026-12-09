using FluentValidation;
using StackDuel.Application.Images;

namespace StackDuel.Application.Commands.Users.UploadUserAvatar;

internal sealed class UploadUserAvatarValidator : AbstractValidator<UploadUserAvatarCommand>
{
    public static readonly int MaxContentBytes = AvatarImageLimits.MaxContentBytes;

    public UploadUserAvatarValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();

        RuleFor(x => x.FileName)
            .Must(ImageSignature.IsPermittedExtension)
            .WithMessage($"File name must end in {string.Join(", ", ImageSignature.PermittedExtensions)}.")
            .When(CarriesAFileName);

        RuleFor(x => x.Content)
            .NotEmpty()
            .Must(content => content.Length <= MaxContentBytes)
            .WithMessage($"Image must be {MaxContentBytes / (1024 * 1024)} MB or smaller.")
            .Must(content => ImageSignature.Detect(content) is not null)
            .WithMessage(
                $"Image must be one of: {string.Join(", ", ImageSignature.SupportedFormats.Select(f => f.ContentType))}."
            );

        RuleFor(x => x)
            .Must(command => ImageSignature.ExtensionMatchesContent(command.FileName, command.Content))
            .WithName(nameof(UploadUserAvatarCommand.Content))
            .WithMessage("File name extension does not match the actual image contents.")
            .When(command =>
                CarriesAFileName(command)
                && ImageSignature.IsPermittedExtension(command.FileName)
                && ImageSignature.Detect(command.Content) is not null
            );
    }

    private static bool CarriesAFileName(UploadUserAvatarCommand command) =>
        ImageSignature.NormalizeExtension(command.FileName) is not null;
}