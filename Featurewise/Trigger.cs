namespace Featurewise;

/// <summary>
/// What invokes a worker from outside the service's own features.
/// </summary>
public enum Trigger
{
    /// <summary>A schedule, such as a job that runs every morning.</summary>
    Schedule,

    /// <summary>Another system, such as a service whose events arrive on a queue the worker reads.</summary>
    External
}
