using Application.Abstractions.Catalog;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Inventory.Queries.GetMyInventory;

// The caller's items. Not cached: it changes with every activity and gates what they can do.
public sealed record GetMyInventoryQuery : IRequest<InventoryResponse>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetMyInventoryQueryHandler : IRequestHandler<GetMyInventoryQuery, InventoryResponse>
{
    private readonly InventoryService _inventory;
    private readonly IItemCatalog _catalog;
    private readonly ICurrentUser _currentUser;

    public GetMyInventoryQueryHandler(InventoryService inventory, IItemCatalog catalog, ICurrentUser currentUser)
    {
        _inventory = inventory;
        _catalog = catalog;
        _currentUser = currentUser;
    }

    public async Task<InventoryResponse> Handle(GetMyInventoryQuery query, CancellationToken ct)
    {
        var inventory = await _inventory.GetOrCreateAsync(new LearnerId(_currentUser.UserId!.Value), ct);
        return inventory.ToResponse(_catalog.All);
    }
}
