using MediatR;
using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;

namespace WidgetCo.Application.Products.Commands.UpdateProduct;

public sealed class UpdateProductHandler(IProductWriteRepository products) : ICommandHandler<UpdateProductCommand, Unit>
{
    public async Task<Unit> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetAsync(command.Id, cancellationToken)
            ?? throw new NotFoundException("Product", command.Id);

        product.Update(command.Name, command.Description, command.Specifications, command.Price, command.IsActive);

        // Throws ConcurrencyException (-> 409) when the rowversion no longer matches.
        await products.UpdateAsync(product, command.Version, cancellationToken);
        return Unit.Value;
    }
}
