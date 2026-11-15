using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using WidgetCo.Application.Ports;

namespace WidgetCo.Api.Tests;

/// <summary>
/// Boots the REAL API (routing, model binding, MediatR, validators, exception mapping) in memory, but with
/// every data-tier port replaced by an NSubstitute stub. No emulator, database or Azure account is needed:
/// this is exactly what the loose coupling (ports and adapters) buys us.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Now = new(2026, 11, 15, 13, 0, 0, TimeSpan.Zero);

    public IUserDirectory Users { get; } = Substitute.For<IUserDirectory>();
    public IProductWriteRepository ProductsWrite { get; } = Substitute.For<IProductWriteRepository>();
    public IProductReadRepository ProductsRead { get; } = Substitute.For<IProductReadRepository>();
    public IProductImageStore Images { get; } = Substitute.For<IProductImageStore>();
    public IProductImageUrlSigner Signer { get; } = Substitute.For<IProductImageUrlSigner>();
    public IOrderCommandQueue Queue { get; } = Substitute.For<IOrderCommandQueue>();
    public IOrderWriteRepository OrdersWrite { get; } = Substitute.For<IOrderWriteRepository>();
    public IOrderReadRepository OrdersRead { get; } = Substitute.For<IOrderReadRepository>();
    public IOrderProcessingReadRepository Metrics { get; } = Substitute.For<IOrderProcessingReadRepository>();
    public IReviewWriteRepository ReviewsWrite { get; } = Substitute.For<IReviewWriteRepository>();
    public IReviewReadRepository ReviewsRead { get; } = Substitute.For<IReviewReadRepository>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development": the store initializer (emulators) and user-secrets are skipped.
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            Replace(services, Users);
            Replace(services, ProductsWrite);
            Replace(services, ProductsRead);
            Replace(services, Images);
            Replace(services, Signer);
            Replace(services, Queue);
            Replace(services, OrdersWrite);
            Replace(services, OrdersRead);
            Replace(services, Metrics);
            Replace(services, ReviewsWrite);
            Replace(services, ReviewsRead);
            Replace<TimeProvider>(services, new FixedTimeProvider(Now));
        });
    }

    private static void Replace<T>(IServiceCollection services, T instance) where T : class
    {
        services.RemoveAll<T>();
        services.AddSingleton(instance);
    }
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
