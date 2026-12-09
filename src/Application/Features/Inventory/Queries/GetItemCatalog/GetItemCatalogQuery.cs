using Application.Abstractions.Catalog;
using Application.Behaviors.Caching;
using Application.Features.Inventory.DTOs;
using MediatR;

namespace Application.Features.Inventory.Queries.GetItemCatalog;

// Every item that exists, with capacities. Any signed-in user; cached.
public sealed record GetItemCatalogQuery : IRequest<IReadOnlyList<ItemDefinitionResponse>>, ICacheableQuery
{
    public string CacheKey => "catalog:items";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

public sealed class GetItemCatalogQueryHandler : IRequestHandler<GetItemCatalogQuery, IReadOnlyList<ItemDefinitionResponse>>
{
    private readonly IItemCatalog _catalog;
    public GetItemCatalogQueryHandler(IItemCatalog catalog) => _catalog = catalog;

    public Task<IReadOnlyList<ItemDefinitionResponse>> Handle(GetItemCatalogQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ItemDefinitionResponse>>(_catalog.All.Select(i => i.ToResponse()).ToList());
}
