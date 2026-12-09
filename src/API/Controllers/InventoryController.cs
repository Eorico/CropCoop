using API.Security;
using Application.Features.Inventory.DTOs;
using Application.Features.Inventory.Queries.GetItemCatalog;
using Application.Features.Inventory.Queries.GetMyInventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Read-only on purpose: items change only through activities (plant, fertilize, harvest, ...),
// never by a client asking for them.
[ApiController]
[Route("api/v1/inventory")]
[Produces("application/json")]
public sealed class InventoryController : ControllerBase
{
    private readonly ISender _sender;
    public InventoryController(ISender sender) => _sender = sender;

    /// <summary>Your items. A new inventory starts with the catalog's starter kit.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<InventoryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await _sender.Send(new GetMyInventoryQuery(), ct));

    /// <summary>Every item that exists, with its storage capacity (any signed-in user).</summary>
    [HttpGet("catalog")]
    [ProducesResponseType<IReadOnlyList<ItemDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Catalog(CancellationToken ct) =>
        Ok(await _sender.Send(new GetItemCatalogQuery(), ct));
}
