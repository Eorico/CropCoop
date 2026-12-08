using Application.Behaviors.Authorization;
using Application.Features.Learning.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Learning.Commands.SubmitDecision;

// The learner's answer to one decision point: option ids only. The server judges it.
// Any "isCorrect" or score a client might send is not part of this contract and is ignored.
public sealed record SubmitDecisionCommand(Guid AttemptId, string DecisionPointId, IReadOnlyList<string> OptionIds)
    : IRequest<Result<DecisionResultResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
