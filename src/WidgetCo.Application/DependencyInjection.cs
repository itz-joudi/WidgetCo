using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WidgetCo.Application.Common.Behaviors;

namespace WidgetCo.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the business tier: MediatR (all handlers in this assembly), the validation pipeline step
    /// and all FluentValidation validators. Called by both composition roots (Api and Functions).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // Handlers ask for TimeProvider instead of calling DateTimeOffset.UtcNow, so tests can control time.
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }
}
