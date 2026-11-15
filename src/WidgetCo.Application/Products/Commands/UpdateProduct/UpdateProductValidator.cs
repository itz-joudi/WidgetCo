using FluentValidation;

namespace WidgetCo.Application.Products.Commands.UpdateProduct;

public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).ProductName();
        RuleFor(c => c.Description).MaximumLength(4000);
        RuleFor(c => c.Price).ProductPrice();
        RuleFor(c => c.Specifications).ProductSpecifications();
        RuleFor(c => c.Version).NotEmpty().WithMessage("Version is required (take it from GET /api/products/{id}).");
    }
}
