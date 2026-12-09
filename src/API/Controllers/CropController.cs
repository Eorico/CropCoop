using API.Extensions;
using API.Security;
using Application.Features.Crops.Commands.FertilizeCrop;
using Application.Features.Crops.Commands.HarvestCrop;
using Application.Features.Crops.Commands.PlantCrop;
using Application.Features.Crops.Commands.WaterCrop;
using Application.Features.Crops.DTOs;
using Application.Features.Crops.Queries.GetCrop;
using Application.Features.Crops.Queries.GetCropCatalog;
using Application.Features.Crops.Queries.GetMyCrops;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// The crop loop: plant, care (water, fertilize), inspect, harvest. Every care action is judged
// by the server and answered with feedback. The catalog is readable by any signed-in user.
[ApiController]
[Route("api/v1/crops")]
[Produces("application/json")]
public sealed class CropController : ControllerBase
{
    private readonly ISender _sender;
    public CropController(ISender sender) => _sender = sender;

    /// <summary>The crops that can be planted, with growth times and yields.</summary>
    [HttpGet("catalog")]
    [ProducesResponseType<IReadOnlyList<CropDefinitionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Catalog(CancellationToken ct) =>
        Ok(await _sender.Send(new GetCropCatalogQuery(), ct));

    /// <summary>Plants a catalog crop on an empty, unlocked plot of your farm, using one of its seeds.</summary>
    [HttpPost("plant")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PlantCropResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Plant(PlantCropCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    /// <summary>Your crops still in the ground, with their condition right now.</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<IReadOnlyList<CropResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await _sender.Send(new GetMyCropsQuery(), ct));

    /// <summary>Inspect one crop: stage, soil moisture, weather, harvest readiness.</summary>
    [HttpGet("{cropId:guid}")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CropResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Inspect(Guid cropId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetCropQuery(cropId), ct));

    /// <summary>Waters a crop. The answer says whether that was the right call, and why.</summary>
    [HttpPost("{cropId:guid}/water")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CareResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Water(Guid cropId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new WaterCropCommand(cropId), ct));

    /// <summary>Fertilizes a crop. The answer says whether that was the right call, and why.</summary>
    [HttpPost("{cropId:guid}/fertilize")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CareResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Fertilize(Guid cropId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new FertilizeCropCommand(cropId), ct));

    /// <summary>Harvests a mature crop once and frees its plot. The yield is worked out by the server.</summary>
    [HttpPost("{cropId:guid}/harvest")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<HarvestResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Harvest(Guid cropId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new HarvestCropCommand(cropId), ct));
}
