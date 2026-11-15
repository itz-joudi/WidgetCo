using FluentValidation;

namespace WidgetCo.Application.Products.Commands.CreateProduct;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(c => c.CategoryId).GreaterThan(0);
        RuleFor(c => c.Name).ProductName();
        RuleFor(c => c.Description).MaximumLength(4000);
        RuleFor(c => c.Price).ProductPrice();
        RuleFor(c => c.Specifications).ProductSpecifications();
    }
}
