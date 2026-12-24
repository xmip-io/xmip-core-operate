namespace Xmip.Surface;

public sealed partial class ClusterSurfaces
{
    // History belongs to the window. It never writes a file or operates a node.
    private sealed record Tabs(Selection[] Files, IOperatorSurface[] Closed, string Selected);

    private readonly Stack<Tabs> _undo = new();
    private readonly Stack<Tabs> _redo = new();

    /// <summary>Whether this window can undo a tab change.</summary>
    public bool CanUndo => _undo.Count != 0;

    /// <summary>Whether this window can redo a tab change.</summary>
    public bool CanRedo => _redo.Count != 0;

    private Tabs Capture(string? selected) =>
        new([.. _loaded], [.. _closedSources], Showing(selected));

    private void Remember(Tabs before)
    {
        _undo.Push(before);
        _redo.Clear();
    }

    /// <summary>Restore the previous tabs and return the selection to show.</summary>
    public string Undo(string? selected) => Restore(_undo, _redo, selected);

    /// <summary>Reapply the last undone tab change.</summary>
    public string Redo(string? selected) => Restore(_redo, _undo, selected);

    private string Restore(Stack<Tabs> from, Stack<Tabs> to, string? selected)
    {
        string showing;
        lock (_naming)
        {
            if (!from.TryPop(out Tabs? previous))
            {
                return Showing(selected);
            }

            to.Push(Capture(selected));
            _closedSources.Clear();
            _closedSources.UnionWith(previous.Closed);
            _loaded.Clear();
            _loaded.AddRange(previous.Files);
            showing = Showing(previous.Selected);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return showing;
    }
}
