using Xmip.Operate;

namespace Xmip.Surface.Test;

/// <summary>
/// What the tests that act share: an action by its type and word, as the
/// runtime declares it (section 30), and a failed Message's Resume, the act
/// the door tests ask of a node.
/// </summary>
internal static class TestActions
{
    /// <summary>The typed identifier of the action <paramref name="word"/>
    /// of the type numbered <paramref name="type"/>.</summary>
    public static uint Of(ushort type, string word)
    {
        return RuntimeLibrary.Rules.Actions.Named(type, word)?.Id
            ?? throw new InvalidOperationException($"the runtime declares no {word} of {type}");
    }

    /// <summary>
    /// The Message of the Journey <paramref name="journey"/>, failed on
    /// <paramref name="node"/>, resumed through <paramref name="surface"/>
    /// as <paramref name="who"/>: what came of it.
    /// </summary>
    public static ObjectActed Resume(
        IOperatorSurface surface, string node, string journey, string who)
    {
        ArgumentNullException.ThrowIfNull(surface);

        return Assert.Single(surface.Act(
            Of(ObjectTypeNumber.Journey, "resume"),
            [new ScopeObject(ObjectTypeNumber.Journey, node, journey, ObjectState.Failed)],
            who,
            caller: null));
    }
}
