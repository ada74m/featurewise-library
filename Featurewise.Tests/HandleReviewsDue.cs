namespace Featurewise.Tests;

// A worker that a schedule and another system both trigger, so tests can see RegisterFeature accept
// [TriggeredBy] on a worker.
[TriggeredBy(Trigger.Schedule, "Monthly")]
[TriggeredBy(Trigger.External, "Payroll")]
public class HandleReviewsDue : Worker<HandleReviewsDue.Args>
{
    public record Args : Link<HandleReviewsDue, Nil>;

    public override Task<Nil> Invoke(Args args, CancellationToken cancellationToken) => Task.FromResult(Nil.Value);
}
