using FluentValidation;
using FluentValidation.Results;
using WidgetCo.Application.Abstractions.Messaging;
using WidgetCo.Application.Common;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Products;

namespace WidgetCo.Application.Products.Commands.CreateProduct;

public sealed class CreateProductHandler(IProductWriteRepository products) : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Guid> Handle(CreateProductCommand command, CancellationToken cancellationToken)
    {
        if (!await products.CategoryExistsAsync(command.CategoryId, cancellationToken))
            throw new ValidationException([new ValidationFailure(nameof(command.CategoryId), $"Category {command.CategoryId} does not exist.")]);

        var product = Product.Create(Ids.NewProductId(), command.CategoryId, command.Name, command.Description,
            command.Specifications, command.Price);

        await products.AddAsync(product, cancellationToken);
        return product.Id;
    }
}
