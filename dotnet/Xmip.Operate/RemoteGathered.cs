namespace Xmip.Operate;

/// <summary>
/// What a node's cluster view answered (<see cref="RemoteNode.Cluster"/>), one
/// of three and never two: the view, a node that gathers none — whose own
/// publication is then the one to follow — or no answer.
/// </summary>
#pragma warning disable CA1815 // never compared: an answer is read by its case, never matched
public readonly union RemoteGathered(RemotePublished, RemoteGathersNone, RemoteUnanswered);
#pragma warning restore CA1815

/// <summary>A publication a node handed over: the text its file holds, and
/// its revision, 0 and empty until its first.</summary>
/// <param name="Text">The publication's text.</param>
/// <param name="Revision">Its revision.</param>
public sealed record RemotePublished(string Text, ulong Revision);

/// <summary>A node that gathers no cluster's view: it declares no monitoring
/// role.</summary>
/// <param name="Said">The node's refusal.</param>
public sealed record RemoteGathersNone(string Said);

/// <summary>A node that did not answer, or refused this caller.</summary>
/// <param name="Said">Why, in the runtime's words.</param>
public sealed record RemoteUnanswered(string Said);
