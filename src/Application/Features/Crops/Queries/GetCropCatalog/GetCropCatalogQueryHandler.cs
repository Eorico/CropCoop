using Application.Abstractions.Catalog;
using Application.Features.Crops.DTOs;
using MediatR;

namespace Application.Features.Crops.Queries.GetCropCatalog;

public sealed class GetCropCatalogQueryHandler : IRequestHandler<GetCropCatalogQuery, IReadOnlyList<CropDefinitionResponse>>
{
    private readonly ICropCatalog _catalog;
    public GetCropCatalogQueryHandler(ICropCatalog catalog) => _catalog = catalog;

    public Task<IReadOnlyList<CropDefinitionResponse>> Handle(GetCropCatalogQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CropDefinitionResponse>>(_catalog.All.Select(d => d.ToResponse()).ToList());
}
