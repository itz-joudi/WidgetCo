using FluentValidation;
using WidgetCo.Domain.Products;

namespace WidgetCo.Application.Products.Commands.UploadProductImage;

public sealed class UploadProductImageValidator : AbstractValidator<UploadProductImageCommand>
{
    public UploadProductImageValidator()
    {
        RuleFor(c => c.ProductId).NotEmpty();
        RuleFor(c => c.ContentType)
            .Must(ImageContentTypes.IsAllowed)
            .WithMessage($"Only these image types are allowed: {string.Join(", ", ImageContentTypes.Allowed)}.");
        RuleFor(c => c.SizeBytes)
            .InclusiveBetween(1, ProductImage.MaxSizeBytes)
            .WithMessage($"The image must be between 1 byte and {ProductImage.MaxSizeBytes / (1024 * 1024)} MB.");
        RuleFor(c => c.Content).NotNull();
    }
}
