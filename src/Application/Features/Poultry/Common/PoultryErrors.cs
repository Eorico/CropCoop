using Domain.Common;

namespace Application.Features.Poultry.Common;

public static class PoultryErrors
{
    public static readonly Error CoopNotFound =
        Error.NotFound("Poultry.CoopNotFound", "You don't have a coop yet. Build one first.");

    public static readonly Error CoopAlreadyExists =
        Error.Conflict("Poultry.CoopAlreadyExists", "You already have a coop.");

    public static Error CoopFull(int capacity) =>
        Error.Conflict("Poultry.CoopFull", $"Your coop is full ({capacity} birds). There is no room for another.");

    public static Error UnknownBreed(string code) =>
        Error.NotFound("Poultry.UnknownBreed", $"There is no breed called '{code}'.");

    public static readonly Error ChickenNotFound =
        Error.NotFound("Poultry.ChickenNotFound", "That bird is not in your coop.");

    public static Error NoEggs(DateTime? nextEggAtUtc) => Error.Conflict("Poultry.NoEggs", nextEggAtUtc is { } at
        ? $"There are no eggs yet. The next one should be ready at {at:u}."
        : "There are no eggs yet. A hen lays only when she is old enough, fed and watered.");

    public static readonly Error NotFeed =
        new("Poultry.NotFeed", "That item is not chicken feed.");

    public static readonly Error EmptyCoop =
        Error.Conflict("Poultry.EmptyCoop", "There are no birds in your coop to feed yet.");
}
