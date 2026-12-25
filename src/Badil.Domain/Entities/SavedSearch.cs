using Badil.Domain.Common;

namespace Badil.Domain.Entities;

public sealed class SavedSearch : Entity
{
    public Guid FactoryId { get; private set; }

    public Guid? CategoryId { get; private set; }

    public string? Keywords { get; private set; }

    // Nullable and not applied as an MVP search filter.
    public int? RadiusKm { get; private set; }

    public bool IsActive { get; private set; }

    private SavedSearch()
    {
    }

    public SavedSearch(
        Guid factoryId,
        Guid? categoryId,
        string? keywords,
        int? radiusKm = null)
    {
        if (factoryId == Guid.Empty)
        {
            throw new DomainException("Factory ID is required.");
        }

        ValidateOptionalRadius(radiusKm);
        FactoryId = factoryId;
        Update(categoryId, keywords);
        RadiusKm = radiusKm;
        IsActive = true;
    }

    public void Update(Guid? categoryId, string? keywords)
    {
        if (categoryId == Guid.Empty)
            throw new DomainException("Category ID cannot be empty.");

        var normalized = Normalize(keywords);
        if (categoryId is null && normalized is null)
            throw new DomainException("A category or search keyword is required.");

        CategoryId = categoryId;
        Keywords = normalized;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static void ValidateOptionalRadius(int? radiusKm)
    {
        if (radiusKm < 0)
        {
            throw new DomainException("Radius cannot be negative.");
        }
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
