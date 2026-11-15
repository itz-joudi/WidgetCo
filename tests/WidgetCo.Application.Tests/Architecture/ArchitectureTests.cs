using MediatR;
using Shouldly;
using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;

namespace WidgetCo.Application.Tests.Architecture;

/// <summary>
/// Tests that guard the ARCHITECTURE itself, so the rubric claims stay true while the code grows:
/// loose coupling (no Azure SDK in the business tier) and a clean CQRS split.
/// </summary>
public class ArchitectureTests
{
    private static readonly System.Reflection.Assembly ApplicationAssembly = typeof(DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly DomainAssembly = typeof(Domain.Orders.Order).Assembly;

    [Theory]
    [InlineData("Azure.")]
    [InlineData("Microsoft.Azure.")]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("WidgetCo.Infrastructure")]
    public void Business_tier_does_not_depend_on_infrastructure_or_Azure_SDKs(string forbiddenPrefix)
    {
        foreach (var assembly in new[] { ApplicationAssembly, DomainAssembly })
        {
            assembly.GetReferencedAssemblies().Select(a => a.Name!)
                .ShouldNotContain(n => n.StartsWith(forbiddenPrefix), $"{assembly.GetName().Name} must not reference {forbiddenPrefix}*");
        }
    }

    [Fact]
    public void Domain_has_no_package_dependencies()
    {
        DomainAssembly.GetReferencedAssemblies().Select(a => a.Name!)
            .ShouldAllBe(n => n.StartsWith("System") || n == "netstandard" || n == "mscorlib");
    }

    [Fact]
    public void Every_request_is_either_a_command_or_a_query()
    {
        var requests = ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetInterfaces().Any(IsRequest))
            .ToList();

        requests.ShouldNotBeEmpty();
        requests.ShouldAllBe(t => t.GetInterfaces().Any(i => IsGeneric(i, typeof(ICommand<>)) || IsGeneric(i, typeof(IQuery<>))));
    }

    [Fact]
    public void Commands_live_in_Commands_folders_and_queries_in_Queries_folders()
    {
        foreach (var type in ApplicationAssembly.GetTypes().Where(t => t.IsClass))
        {
            if (type.GetInterfaces().Any(i => IsGeneric(i, typeof(ICommand<>))))
                type.Namespace.ShouldNotBeNull().ShouldContain(".Commands.");
            if (type.GetInterfaces().Any(i => IsGeneric(i, typeof(IQuery<>))))
                type.Namespace.ShouldNotBeNull().ShouldContain(".Queries.");
        }
    }

    [Fact]
    public void Query_handlers_never_depend_on_write_repositories_or_queues()
    {
        var queryHandlers = ApplicationAssembly.GetTypes()
            .Where(t => t.GetInterfaces().Any(i => IsGeneric(i, typeof(IQueryHandler<,>))));

        foreach (var handler in queryHandlers)
        {
            var dependencies = handler.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType.Name);
            dependencies.ShouldNotContain(n => n.Contains("Write") || n.Contains("Queue") || n.Contains("Store"),
                $"{handler.Name} is a query handler and must only use read ports");
        }
    }

    [Fact]
    public void Range_partitioned_stores_get_random_ids_and_cosmos_gets_time_ordered_ids()
    {
        Ids.NewUserId().Version.ShouldBe(4);
        Ids.NewProductId().Version.ShouldBe(4);
        Ids.NewImageId().Version.ShouldBe(4);
        Ids.NewOrderId().Version.ShouldBe(7);
        Ids.NewReviewId().Version.ShouldBe(7);
    }

    private static bool IsRequest(Type i) => IsGeneric(i, typeof(IRequest<>));

    private static bool IsGeneric(Type type, Type openGeneric) => type.IsGenericType && type.GetGenericTypeDefinition() == openGeneric;
}
