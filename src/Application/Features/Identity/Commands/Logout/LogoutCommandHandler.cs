using Application.Abstractions.Security;
using MediatR;

namespace Application.Features.Identity.Commands.Logout;

public sealed class LogoutCommandHandler : IRequestHandler<LogoutCommand>
{
    private readonly IRefreshTokenFactory _factory;
    private readonly IRefreshTokenStore _store;
    private readonly TimeProvider _time;

    public LogoutCommandHandler(IRefreshTokenFactory factory, IRefreshTokenStore store, TimeProvider time)
    {
        _factory = factory;
        _store = store;
        _time = time;
    }

    // Always succeeds, so the response never reveals whether a token was valid.
    public async Task Handle(LogoutCommand cmd, CancellationToken ct)
    {
        var token = await _store.GetByHashAsync(_factory.Hash(cmd.RefreshToken), ct);
        if (token is not null)
            await _store.RevokeFamilyAsync(token.FamilyId, _time.GetUtcNow().UtcDateTime, ct);
    }
}
