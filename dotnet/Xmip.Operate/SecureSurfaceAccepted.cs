namespace Xmip.Operate;

/// <summary>
/// What an <see cref="SecureSurfaceListener.Accept"/> handed over (section 21),
/// one of four and never two: a session whose handshake finished, a browser
/// whose certificate the anchors refused, a listener that was stopped, or a
/// handshake that did not finish for any other reason. Xmip's own fixed
/// answer, so a union: a switch over it names every case.
/// </summary>
#pragma warning disable CA1815 // never compared: an acceptance is read by its case, never matched
public readonly union SecureSurfaceAccepted(
    HandshakeFinished, BrowserRefused, ListenerStopped, HandshakeFailed);
#pragma warning restore CA1815

/// <summary>A session whose handshake finished, now its holder's.</summary>
/// <param name="Session">The session.</param>
public sealed record HandshakeFinished(SecureSurfaceSession Session);

/// <summary>A browser's certificate the anchors refused — what a host tells
/// its audit.</summary>
/// <param name="Said">Why, in the runtime's words.</param>
public sealed record BrowserRefused(string Said);

/// <summary>The listener was stopped, and accepts no more.</summary>
public sealed record ListenerStopped;

/// <summary>A handshake that did not finish for any other reason: a probe
/// that connects and hangs up, say. It never ends the listener.</summary>
/// <param name="Said">Why, in the runtime's words.</param>
public sealed record HandshakeFailed(string Said);
