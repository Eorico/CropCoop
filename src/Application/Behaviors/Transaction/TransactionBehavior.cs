using MediatR;

namespace Application.Behaviors.Transaction;

// Pipeline slot for the unit of work. Phase 1 only reserves its place in the order;
// the MongoDB session/transaction (IUnitOfWork) is added when the first command
// that spans documents arrives. Until then it passes requests through.
public sealed class TransactionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request,
        RequestHandlerDelegate<TResponse> next, CancellationToken ct) => next();
}
