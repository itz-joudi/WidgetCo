using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Orders.ReadModel;

namespace WidgetCo.Application.Orders.Commands.ProjectOrderProcessing;

/// <summary>
/// Sent by the ProjectOrderProcessing Function with a batch of changed order documents from the Cosmos
/// change feed. Returns how many read-model entries were written.
/// </summary>
public sealed record ProjectOrderProcessingCommand(IReadOnlyList<OrderChange> Changes) : ICommand<int>;
