namespace Featurewise;

/// <summary>
/// Marks a query as a landing feature: where a kind of user generally starts.
/// </summary>
/// <param name="caption">Who starts here, such as <c>"Traveller"</c> or <c>"Clerk"</c>, or
/// <see langword="null"/> to leave it unsaid.</param>
/// <remarks>
/// <para>
/// A landing feature is a query, and usually one without arguments, since a user who starts there has
/// nothing to supply yet. <c>RegisterFeature</c> rejects the attribute on a command or a worker.
/// </para>
/// <para>
/// The attribute describes the service for its readers, such as a diagram of its features, and changes
/// nothing about how the feature is invoked.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class LandingAttribute(string? caption = null) : Attribute
{
    /// <summary>Who starts here, or <see langword="null"/> if it's unsaid.</summary>
    public string? Caption { get; } = caption;
}
