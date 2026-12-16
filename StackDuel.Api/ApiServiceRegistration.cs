using Asp.Versioning;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using StackDuel.Api.Authorization;
using StackDuel.Api.Extensions;
using StackDuel.Api.Hubs;
using StackDuel.Api.LanguageServer;
using StackDuel.Api.Middleware;
using StackDuel.Api.RateLimiting;
using StackDuel.Api.Settings;
using StackDuel.Application.Notifications;
using StackDuel.Infrastructure;
using System.Text.Json.Serialization;

namespace StackDuel.Api;

public static class ApiServiceRegistration
{
    private const string CorsPolicyName = "AllowedOrigins";

    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1);
                options.AssumeDefaultVersionWhenUnspecified = true;
            })
            .AddMvc();
        services.AddOpenApi();

        var corsOptions = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()
            ?? throw new InvalidOperationException(
                $"Configuration section '{CorsOptions.SectionName}' is missing or invalid."
            );

        services.AddSingleton(corsOptions);
        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy =>
            {
                policy.WithOrigins(corsOptions.AllowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
            });
        });

        services.AddAuth0(configuration);
        services.AddAppInsights(configuration);
        services.AddScoped<AccountContextMiddleware>();
        services.AddAttributeRateLimiting();

        services
            .AddSignalR()
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });
        services.AddSingleton<IGameNotificationService, SignalRGameNotificationService>();
        services.AddSingleton<ISubmissionNotificationService, SignalRSubmissionNotificationService>();
        services.AddSingleton<IAchievementNotificationService, SignalRAchievementNotificationService>();

        return services;
    }

    // Applied before UseGlobalExceptionHandler in Program.cs: the exception handler
    // clears the response (including headers) when it catches an unhandled exception,
    // so CORS must already be registered upstream or error responses come back with
    // no Access-Control-Allow-Origin header and the browser blocks them outright.
    public static IApplicationBuilder UseApiCors(this IApplicationBuilder app) => app.UseCors(CorsPolicyName);

    public static void UseApi(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseHttpsRedirection();
        app.UseWebSockets();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.UseMiddleware<AccountContextMiddleware>();
        app.MapControllers();
        app.MapHub<PlayerHub>("/hubs/player");
        app.Map("/hubs/language-server", LanguageServerBridgeEndpoint.HandleAsync).RequireAuthorization();
    }
}