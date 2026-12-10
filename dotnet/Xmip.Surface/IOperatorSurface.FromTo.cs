namespace Xmip.Surface;

// From and to on every observation (the owner, 2026-11-10): read once here,
// for every view, command and cmdlet; the one rule is the runtime's
// (observe::topology::from_to, section 8; ADR-0052, amendment 2026-11-11).
public partial interface IOperatorSurface
{
    /// <summary>
    /// Where the work observed at <paramref name="scope"/> came from and where
    /// it went, as the runtime says it for the scope where the publication
    /// draws it, else for the nearest thing above it that the publication
    /// draws where what is beneath that carries its traffic
    /// (<see cref="Operate.FromTo.Beneath"/>) — a record beneath a Receive
    /// Location has its Location's, a node's capability none (ADR-0052,
    /// amendment 2026-12-09). <see cref="Operate.FromTo.None"/> otherwise, or
    /// where the surface publishes no topology.
    /// </summary>
    public Operate.FromTo FromTo(string scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        if (Topology().Paths is not { Count: > 0 } paths)
        {
            return Operate.FromTo.None;
        }

        string own = ScopeTree.Join(ScopeTree.Parts(scope));

        for (string at = own; ; at = ScopeTree.Parent(at))
        {
            if (paths.TryGetValue(at, out Operate.FromTo? said))
            {
                return at == own || said.Beneath ? said : Operate.FromTo.None;
            }

            if (at == ScopeTree.Root)
            {
                return Operate.FromTo.None;
            }
        }
    }
}
