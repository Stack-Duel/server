using FluentValidation;
using NetArchTest.Rules;
using StackDuel.Application.Commands;
using StackDuel.Application.Queries;
using System.Reflection;

namespace StackDuel.ArchitectureTests;

public class ApplicationConventionTests
{
    private const int MessagesAwaitingVisibilityNormalization = 45;
    private const int ControllersAwaitingFacadeRemoval = 17;
    private const int HandlersAwaitingValidationBehaviour = 56;
    private const int ServicesAwaitingFacadeRemoval = 17;

    private static readonly Assembly ApplicationAssembly = typeof(ICommand).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Api.Controllers.GameController).Assembly;

    [Fact]
    public void Handlers_Are_Internal()
    {
        IReadOnlyList<string> publiclyVisible = [.. Handlers().Where(handler => handler.IsVisible).Select(Name)];

        Assert.Empty(publiclyVisible);
    }

    [Fact]
    public void Handlers_Are_Sealed()
    {
        IReadOnlyList<string> unsealed = [.. Handlers().Where(handler => !handler.IsSealed).Select(Name)];

        Assert.Empty(unsealed);
    }

    [Fact]
    public void Messages_Are_Public()
    {
        IReadOnlyList<string> internalMessages = [.. Messages().Where(message => !message.IsVisible).Select(Name)];

        AssertRatchet(internalMessages, MessagesAwaitingVisibilityNormalization, nameof(MessagesAwaitingVisibilityNormalization));
    }

    [Fact]
    public void Handlers_Do_Not_Take_A_Validator()
    {
        IReadOnlyList<string> handlersTakingAValidator = [.. Handlers().Where(TakesAValidator).Select(Name)];

        AssertRatchet(handlersTakingAValidator, HandlersAwaitingValidationBehaviour, nameof(HandlersAwaitingValidationBehaviour));
    }

    [Fact]
    public void Controllers_Depend_Only_On_Mediator()
    {
        IReadOnlyList<string> controllersTakingAService =
        [
            .. ApiAssembly
                .GetTypes()
                .Where(type => type.Name.EndsWith("Controller", StringComparison.Ordinal))
                .Where(controller =>
                    controller
                        .GetConstructors()
                        .SelectMany(constructor => constructor.GetParameters())
                        .Any(parameter => parameter.ParameterType.Name.EndsWith("Service", StringComparison.Ordinal))
                )
                .Select(Name),
        ];

        AssertRatchet(controllersTakingAService, ControllersAwaitingFacadeRemoval, nameof(ControllersAwaitingFacadeRemoval));
    }

    [Fact]
    public void Application_Services_Do_Not_Depend_On_Mediator()
    {
        TestResult result = Types
            .InAssembly(ApplicationAssembly)
            .That()
            .ResideInNamespaceStartingWith("StackDuel.Application.Services")
            .And()
            .HaveNameEndingWith("Service")
            .Should()
            .NotHaveDependencyOn("MediatR")
            .GetResult();

        IReadOnlyList<string> facades = [.. result.FailingTypeNames ?? []];

        AssertRatchet(facades, ServicesAwaitingFacadeRemoval, nameof(ServicesAwaitingFacadeRemoval));
    }

    private static void AssertRatchet(IReadOnlyList<string> violations, int baseline, string baselineName)
    {
        Assert.True(
            violations.Count <= baseline,
            $"{violations.Count} violations exceeds the {baseline} recorded in {baselineName}. "
                + $"New violations are not allowed. Offenders: {string.Join(", ", violations)}"
        );

        Assert.True(
            violations.Count == baseline,
            $"Only {violations.Count} violations remain but {baselineName} still says {baseline}. "
                + $"Lower {baselineName} to {violations.Count} to lock the progress in."
        );
    }

    private static IEnumerable<Type> Handlers() =>
        ApplicationAssembly.GetTypes().Where(type => Implements(type, ClosesHandlerInterface));

    private static IEnumerable<Type> Messages() =>
        ApplicationAssembly.GetTypes().Where(type => Implements(type, ClosesMessageInterface));

    private static bool Implements(Type type, Func<Type, bool> predicate) =>
        !type.IsAbstract && !type.IsInterface && type.GetInterfaces().Any(predicate);

    private static bool ClosesHandlerInterface(Type contract) =>
        contract.IsGenericType
        && (
            contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
            || contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
        );

    private static bool ClosesMessageInterface(Type contract) =>
        contract == typeof(ICommand)
        || (
            contract.IsGenericType
            && (
                contract.GetGenericTypeDefinition() == typeof(ICommand<>)
                || contract.GetGenericTypeDefinition() == typeof(IQuery<>)
            )
        );

    private static bool TakesAValidator(Type handler) =>
        handler
            .GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Any(parameter =>
                parameter.ParameterType.IsGenericType
                && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IValidator<>)
            );

    private static string Name(Type type) => type.Name;
}