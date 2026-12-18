using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using StackDuel.Api;
using StackDuel.Application.Messaging;

namespace StackDuel.IntegrationTests.Infrastructure;

public sealed class StackDuelApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services
                .AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            ReplaceMessagePublisherWithNoOp(services);
            RemoveBrokerConnection(services);
            RemoveScheduledJobs(services);

            RemoveHostedService(
                services,
                "StackDuel.Infrastructure.Messaging.Consumers.RabbitMqConsumerService, StackDuel.Infrastructure"
            );
            RemoveHostedService(
                services,
                "StackDuel.Infrastructure.Messaging.Consumers.AzureServiceBusConsumerService, StackDuel.Infrastructure"
            );
        });
    }

    private static void ReplaceMessagePublisherWithNoOp(IServiceCollection services)
    {
        services.RemoveAll<IMessagePublisher>();
        services.AddScoped<IMessagePublisher, NoOpMessagePublisher>();
    }

    private static void RemoveBrokerConnection(IServiceCollection services) => services.RemoveAll<IConnection>();

    private static void RemoveScheduledJobs(IServiceCollection services)
    {
        ServiceDescriptor[] quartzHostedServices =
        [
            .. services.Where(d =>
                d.ServiceType == typeof(IHostedService)
                && d.ImplementationType?.FullName?.StartsWith("Quartz.", StringComparison.Ordinal) == true
            ),
        ];

        foreach (ServiceDescriptor descriptor in quartzHostedServices)
            services.Remove(descriptor);
    }

    private static void RemoveHostedService(IServiceCollection services, string assemblyQualifiedTypeName)
    {
        Type? implementationType = Type.GetType(assemblyQualifiedTypeName);
        if (implementationType is null)
            return;

        ServiceDescriptor? descriptor = services.SingleOrDefault(d =>
            d.ServiceType == typeof(IHostedService) && d.ImplementationType == implementationType
        );

        if (descriptor is not null)
            services.Remove(descriptor);
    }
}