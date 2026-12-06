using Application.Abstractions.Persistence;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Context;

internal static class MongoErrors
{
    // Runs a write and turns a unique-index violation into the Application's exception.
    public static async Task GuardUniqueAsync(Func<Task> write, string what)
    {
        try
        {
            await write();
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new UniqueConstraintViolationException($"{what} already exists.", ex);
        }
    }
}
