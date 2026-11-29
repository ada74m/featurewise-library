namespace Featurewise.Tests;

// A landing feature, where an employee starts, so tests can see RegisterFeature accept [Landing] on a query.
[Landing("Employee")]
public class StaffDirectory : Query<StaffDirectory.Args, string>
{
    public record Args : Link<StaffDirectory, string>;

    public override Task<string> Invoke(Args args, CancellationToken cancellationToken) => Task.FromResult("everyone");
}
