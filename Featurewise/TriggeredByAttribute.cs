namespace Featurewise;

/// <summary>
/// Says what invokes a worker from outside the service's own features: a schedule, or another system.
/// </summary>
/// <param name="trigger">What invokes the worker.</param>
/// <param name="label">What the trigger is called, such as <c>"Daily"</c> for a schedule or
/// <c>"PricingService"</c> for another system, or <see langword="null"/> to leave it unnamed.</param>
/// <remarks>
/// <para>
/// A worker that a feature of the same service invokes is found from that feature's
/// <see cref="EmitsLinksToAttribute{TFeature}"/>. A schedule or another system lies outside the code, in
/// the service's infrastructure or elsewhere, so this attribute says so instead. Keep the label to what a
/// reader needs, such as <c>"Daily"</c>, rather than copying the schedule's expression, which belongs to
/// the infrastructure.
/// </para>
/// <para>
/// A worker may have the attribute more than once. Only a worker can have it: a query or a command has a
/// caller waiting, and <c>RegisterFeature</c> rejects it on either. It describes the service for its
/// readers, such as a diagram of its features, and changes nothing about how the worker is invoked.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class TriggeredByAttribute(Trigger trigger, string? label = null) : Attribute
{
    /// <summary>What invokes the worker.</summary>
    public Trigger Trigger { get; } = trigger;

    /// <summary>What the trigger is called, or <see langword="null"/> if it's unnamed.</summary>
    public string? Label { get; } = label;
}
