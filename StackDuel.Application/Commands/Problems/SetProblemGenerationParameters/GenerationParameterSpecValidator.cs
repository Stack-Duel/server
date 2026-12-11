using FluentValidation;
using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Application.Commands.Problems.SetProblemGenerationParameters;

internal sealed class GenerationParameterSpecValidator : AbstractValidator<GenerationParameterSpec>
{
    public GenerationParameterSpecValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);

        RuleFor(x => x.ValueType)
            .Must(GenerationValueTypes.IsSupported)
            .WithMessage(parameter =>
                $"'{parameter.ValueType}' is not a supported value type. Use one of: "
                + $"{string.Join(", ", GenerationValueTypes.Supported)}."
            );

        RuleFor(x => x.Constraints)
            .Must(constraints => constraints.Select(constraint => constraint.Kind).Distinct().Count() == constraints.Count)
            .WithMessage("A parameter cannot carry the same constraint twice.");

        RuleForEach(x => x.Constraints)
            .Must((parameter, constraint) => GenerationTypeCatalog.Allows(parameter.ValueType, constraint.Kind))
            .When(x => GenerationValueTypes.IsSupported(x.ValueType))
            .WithMessage(
                (parameter, constraint) => $"A {parameter.ValueType} parameter has no {Describe(constraint.Kind)}."
            );

        RuleFor(x => x)
            .Must(HasOrderedRange)
            .WithMessage("Max must be greater than or equal to min.");

        RuleFor(x => x)
            .Must(HasOrderedLength)
            .WithMessage("Maximum length must be greater than or equal to minimum length.");

        RuleFor(x => x)
            .Must(HasSatisfiableLength)
            .WithMessage($"Length must be between 0 and {GenerationValueTypes.MaxLength}.");

        RuleFor(x => x)
            .Must(HasUsableCharset)
            .WithMessage("Charset must not be blank when provided.");

        RuleFor(x => x)
            .Must(HasSatisfiableCharset)
            .WithMessage($"Charset must not exceed {GenerationValueTypes.MaxCharsetLength} characters.");

        RuleFor(x => x)
            .Must(HasSatisfiableDistinctRange)
            .WithMessage("Distinct cannot be satisfied: the range holds fewer values than the maximum length.");
    }

    private static bool HasSatisfiableLength(GenerationParameterSpec parameter)
    {
        LengthConstraint? length = parameter.Constraint<LengthConstraint>();

        if (length is null)
            return true;

        return length.Min is null or >= 0
            && length.Min is null or <= GenerationValueTypes.MaxLength
            && length.Max is null or >= 0
            && length.Max is null or <= GenerationValueTypes.MaxLength;
    }

    private static string Describe(string constraintKind) =>
        constraintKind switch
        {
            GenerationConstraintKinds.Range => "minimum or maximum",
            GenerationConstraintKinds.Length => "length",
            GenerationConstraintKinds.Charset => "charset",
            _ => $"{constraintKind} constraint",
        };

    private static bool HasOrderedRange(GenerationParameterSpec parameter) =>
        parameter.Constraint<RangeConstraint>() is not { Min: { } min, Max: { } max } || max >= min;

    private static bool HasOrderedLength(GenerationParameterSpec parameter) =>
        parameter.Constraint<LengthConstraint>() is not { Min: { } min, Max: { } max } || max >= min;

    private static bool HasUsableCharset(GenerationParameterSpec parameter) =>
        parameter.Constraint<CharsetConstraint>() is not { } charset || !string.IsNullOrEmpty(charset.Chars);

    private static bool HasSatisfiableCharset(GenerationParameterSpec parameter) =>
        parameter.Constraint<CharsetConstraint>()?.Chars is not { } chars
        || chars.Length <= GenerationValueTypes.MaxCharsetLength;

    private static bool HasSatisfiableDistinctRange(GenerationParameterSpec parameter)
    {
        if (!parameter.Has(GenerationConstraintKinds.Distinct))
            return true;

        RangeConstraint? range = parameter.Constraint<RangeConstraint>();
        LengthConstraint? length = parameter.Constraint<LengthConstraint>();

        if (range?.Min is not { } min || range.Max is not { } max || length?.Max is not { } maxLength)
            return true;

        return Math.Floor(max) - Math.Ceiling(min) + 1 >= maxLength;
    }
}