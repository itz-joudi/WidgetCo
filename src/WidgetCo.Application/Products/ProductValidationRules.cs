using FluentValidation;
using WidgetCo.Domain.Products;

namespace WidgetCo.Application.Products;

/// <summary>Reusable rules so CreateProduct and UpdateProduct validate exactly the same way.</summary>
internal static class ProductValidationRules
{
    public static IRuleBuilderOptions<T, string> ProductName<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty().MaximumLength(200);

    /// <summary>Must fit the SQL column decimal(18,2).</summary>
    public static IRuleBuilderOptions<T, decimal> ProductPrice<T>(this IRuleBuilder<T, decimal> rule)
        => rule.GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);

    public static IRuleBuilderOptions<T, IReadOnlyDictionary<string, string>?> ProductSpecifications<T>(
        this IRuleBuilder<T, IReadOnlyDictionary<string, string>?> rule)
        => rule.Must(s => s is null || s.Count <= Product.MaxSpecifications)
               .WithMessage($"A product can have at most {Product.MaxSpecifications} specifications.");
}
