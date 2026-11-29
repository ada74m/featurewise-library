namespace Featurewise;

/// <summary>
/// Says that a feature, as a side effect, sends links to <typeparamref name="TFeature"/> through a
/// channel, such as a queue or an email.
/// </summary>
/// <typeparam name="TFeature">The feature the emitted links invoke.</typeparam>
/// <param name="channel">How the links travel.</param>
/// <param name="label">What the channel is called, such as <c>"Internal"</c>, or
/// <see langword="null"/> to leave it unnamed.</param>
/// <remarks>
/// <para>
/// A feature's result says which links it offers its caller. A link that goes elsewhere, through a facility
/// the feature depends on, isn't in the result, and the code can't say which channel carries it, since
/// that's the facility's implementation's business. This attribute says so instead.
/// </para>
/// <para>
/// A feature may have the attribute more than once. It describes the service for its readers, such as a
/// diagram of its features, and changes nothing about how the feature is invoked.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class EmitsLinksToAttribute<TFeature>(Channel channel, string? label = null) : Attribute
    where TFeature : IFeature
{
    /// <summary>How the links travel.</summary>
    public Channel Channel { get; } = channel;

    /// <summary>What the channel is called, or <see langword="null"/> if it's unnamed.</summary>
    public string? Label { get; } = label;
}
