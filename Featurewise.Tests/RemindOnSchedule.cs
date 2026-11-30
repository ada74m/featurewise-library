namespace Featurewise.Tests;

// A command marked [TriggeredBy], which only a worker can be, so RegisterFeature must reject it.
[TriggeredBy(Trigger.Schedule)]
public class RemindOnSchedule : Command<RemindOnSchedule.Args, bool>
{
    public record Args : Link<RemindOnSchedule, bool>;

    public override Task<bool> Invoke(Args args, CancellationToken cancellationToken) => Task.FromResult(true);
}
