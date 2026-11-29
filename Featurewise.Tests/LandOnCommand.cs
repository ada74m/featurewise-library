namespace Featurewise.Tests;

// A command marked [Landing], which only a query can be, so RegisterFeature must reject it.
[Landing]
public class LandOnCommand : Command<LandOnCommand.Args, bool>
{
    public record Args : Link<LandOnCommand, bool>;

    public override Task<bool> Invoke(Args args, CancellationToken cancellationToken) => Task.FromResult(true);
}
