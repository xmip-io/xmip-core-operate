namespace Xmip.Operate;

/// <summary>
/// What <see cref="RuntimeDatabases.TryUpgrade"/> answered for a server: this
/// build's schema version and one script to each database (section 20).
/// </summary>
/// <param name="Server">The server it was asked for, as the line named it.</param>
/// <param name="Version">This build's schema version.</param>
/// <param name="Scripts">One to each database, in the order to run them.</param>
public sealed record DatabaseUpgrade(
    string Server, uint Version, IReadOnlyList<DatabaseScript> Scripts);
