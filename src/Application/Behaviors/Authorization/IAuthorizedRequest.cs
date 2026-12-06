namespace Application.Behaviors.Authorization;

// A request that only signed-in users may send. List roles to restrict it further;
// leave the list empty to allow any authenticated user.
// Resource ownership (self / own section) is checked in Phase 2.
public interface IAuthorizedRequest
{
    IReadOnlyCollection<string> RequiredRoles { get; }
}
