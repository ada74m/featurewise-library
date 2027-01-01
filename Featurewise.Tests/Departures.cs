using System.Text.Json.Serialization;

namespace Featurewise.Tests;

// Its result holds types with cases, in a list and in a property, so tests can see how those are serialized.
public class Departures : Query<Departures.Args, Departures.Result>
{
    public record Args : Link<Departures, Result>;

    public record Result(IReadOnlyList<Entry> Employees, Notice? Notice = null);

    public record Entry(string EmployeeId, Firing Firing);

    // A link to fire the employee, or the reason there isn't one.
    public abstract record Firing
    {
        public record Available(Fire.Args LinkToFire) : Firing;

        public record AlreadyLeft : Firing;
    }

    // Says for itself how its cases are written.
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(Weeks), "weeks")]
    public abstract record Notice
    {
        public record Weeks(int Count) : Notice;
    }

    public override Task<Result> Invoke(Args args, CancellationToken cancellationToken) =>
        Task.FromResult(new Result([]));
}
