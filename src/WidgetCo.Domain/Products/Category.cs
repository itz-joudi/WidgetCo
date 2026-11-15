using WidgetCo.Domain.Common;

namespace WidgetCo.Domain.Products;

public sealed class Category
{
    private Category() { } // for EF Core

    public Category(int id, string name)
    {
        Id = id;
        Name = Guard.Required(name, nameof(Name), 100);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = null!;
}
