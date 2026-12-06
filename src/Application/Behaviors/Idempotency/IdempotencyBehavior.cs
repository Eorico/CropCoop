using MediatR;

namespace Application.Behaviors.Idempotency;

// Pipeline slot for idempotency. Phase 1 only reserves its place in the order;
// the stored-key check (replay returns the first result) is added in Phase 4A,
// when the first scored command exists. Until then it passes requests through.
public sealed class IdempotencyBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request,
        RequestHandlerDelegate<TResponse> next, CancellationToken ct) => next();
}
