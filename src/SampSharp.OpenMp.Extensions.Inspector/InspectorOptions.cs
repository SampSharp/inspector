namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// The options of the inspector.
/// </summary>
public class InspectorOptions
{
    /// <summary>
    /// Gets or sets the port of the web page, which only listens on localhost.
    /// </summary>
    public int Port { get; set; } = 5075;

    /// <summary>
    /// Gets or sets a value indicating whether the inspector also runs outside the Development environment.
    /// </summary>
    public bool AllowOutsideDevelopment { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the page can change property values and destroy entities.
    /// </summary>
    public bool AllowModifications { get; set; }

    /// <summary>
    /// Gets or sets the number of events which are kept. 0 disables the event log.
    /// </summary>
    public int EventLogCapacity { get; set; } = 500;

    /// <summary>
    /// Gets the names of the events which are not logged. By default those which are raised many times per second.
    /// </summary>
    public ISet<string> IgnoredEvents { get; } = new HashSet<string>
    {
        "OnPlayerUpdate",
        "OnUnoccupiedVehicleUpdate",
        "OnTrailerUpdate"
    };
}
