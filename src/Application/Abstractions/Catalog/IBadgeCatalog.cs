using Domain.Gamification.ValueObjects;

namespace Application.Abstractions.Catalog;

public interface IBadgeCatalog
{
    IReadOnlyList<BadgeDefinition> All { get; }
    BadgeDefinition? Find(string code);
}
