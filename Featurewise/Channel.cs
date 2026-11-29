namespace Featurewise;

/// <summary>
/// How a link a feature emits reaches whoever follows it.
/// </summary>
public enum Channel
{
    /// <summary>A message queue, from which an entrypoint takes the link and invokes it.</summary>
    Queue,

    /// <summary>An email, which carries the link as a URL for its reader to follow.</summary>
    Email
}
