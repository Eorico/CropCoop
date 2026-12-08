using Domain.Learning.ValueObjects;

namespace Application.Abstractions.Catalog;

// Learning activities and their decision points (game content, with answer keys). Read-only.
public interface IActivityCatalog
{
    IReadOnlyList<Activity> All { get; }
    Activity? Find(string code);
}
