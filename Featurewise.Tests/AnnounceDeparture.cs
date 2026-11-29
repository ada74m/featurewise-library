namespace Featurewise.Tests;

// Emits links to HandleEmployeeLeft through a queue and to EmployeeReview by email, so tests can see that
// [EmitsLinksTo] changes nothing about registering or invoking a feature.
[EmitsLinksTo<HandleEmployeeLeft>(Channel.Queue, "Internal")]
[EmitsLinksTo<EmployeeReview>(Channel.Email)]
public class AnnounceDeparture : Command<AnnounceDeparture.Args, bool>
{
    public record Args(string EmployeeId) : Link<AnnounceDeparture, bool>;

    public override Task<bool> Invoke(Args args, CancellationToken cancellationToken) => Task.FromResult(true);
}
