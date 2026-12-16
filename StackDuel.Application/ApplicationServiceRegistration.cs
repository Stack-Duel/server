using FluentValidation;
using MediatR.NotificationPublishers;
using Microsoft.Extensions.DependencyInjection;
using StackDuel.Application.Authorization;
using StackDuel.Application.Behaviors;
using StackDuel.Application.Events;
using StackDuel.Application.Games;
using StackDuel.Application.Problems;
using StackDuel.Application.ProblemValidation;
using StackDuel.Application.Services.FeatureFlags;
using StackDuel.Application.Services.Problems;
using StackDuel.Application.Services.Users;
using StackDuel.Application.Submissions;
using StackDuel.Domain.Feedback.Entities;
using StackDuel.Domain.Feedback.Factories;
using StackDuel.Domain.Problems.Entities;
using StackDuel.Domain.SeedWork;
using StackDuel.Domain.Submissions.Entities;
using StackDuel.Domain.Submissions.Factories;
using StackDuel.Domain.Users.Entities;
using StackDuel.Domain.Users.Factories;

namespace StackDuel.Application;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ApplicationServiceRegistration).Assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.NotificationPublisher = new TaskWhenAllPublisher();
        });
        services.AddValidatorsFromAssembly(typeof(ApplicationServiceRegistration).Assembly, includeInternalTypes: true);
        services.AddMemoryCache();

        services.AddFactories();
        services.AddServices();
        services.AddAuthorization();
        services.AddScoped<IDomainEventDispatcher, MediatRDomainEventDispatcher>();
        services.AddScoped<UserContext>();

        return services;
    }

    private static IServiceCollection AddAuthorization(this IServiceCollection services)
    {
        services.AddScoped<IOwnershipPolicy<Problem>, ProblemOwnershipPolicy>();

        services.AddScoped<IAuthorizationHandler, OwnershipRequirementHandler<Problem>>();
        services.AddScoped<IAuthorizationHandler, PermissionRequirementHandler>();

        return services;
    }

    private static IServiceCollection AddFactories(this IServiceCollection services)
    {
        services.AddScoped<IAggregateFactory<User, CreateUserParams>, UserFactory>();
        services.AddScoped<IAggregateFactory<Submission, CreateSubmissionParams>, SubmissionFactory>();
        services.AddScoped<
            IAggregateFactory<FeedbackSubmission, CreateFeedbackSubmissionParams>,
            FeedbackSubmissionFactory
        >();

        return services;
    }

    private static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddScoped<IUserAccessContextCache, UserAccessContextCache>();
        services.AddScoped<IUsernameGeneratorService, UsernameGeneratorService>();
        services.AddScoped<ISlugService, SlugService>();
        services.AddScoped<IProblemLimitService, ProblemLimitService>();
        services.AddScoped<IProblemTrackLanguagePolicy, ProblemTrackLanguagePolicy>();
        services.AddScoped<IFeatureFlagResolutionService, FeatureFlagResolutionService>();

        foreach (string gameModeKey in new[] { "solo_rush", "duel", "ffa" })
        {
            string key = gameModeKey;
            services.AddScoped<IProblemSelectionStrategy>(sp => new DifficultyRampProblemSelectionStrategy(
                key,
                sp.GetRequiredService<IProblemReadRepository>()
            ));
        }
        services.AddScoped<IProblemSelectionStrategyResolver, ProblemSelectionStrategyResolver>();
        services.AddScoped<IGameProblemSequencer, GameProblemSequencer>();
        services.AddScoped<IGameExpiryCanceller, GameExpiryCanceller>();
        services.AddScoped<IGameProblemAdvancer, GameProblemAdvancer>();
        services.AddScoped<IGameConcurrencyGuard, GameConcurrencyGuard>();
        services.AddScoped<IProblemValidationConcurrencyGuard, ProblemValidationConcurrencyGuard>();
        services.AddScoped<IGameJoiner, GameJoiner>();
        services.AddScoped<IGameProblemCompleter, GameProblemCompleter>();
        services.AddScoped<ISubmissionCreator, SubmissionCreator>();

        return services;
    }
}