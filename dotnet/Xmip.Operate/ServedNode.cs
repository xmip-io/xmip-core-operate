using System.Text;
using Xmip.Abi.Module;
using Xmip.Abi.Operate;

namespace Xmip.Operate;

/// <summary>
/// An operate listener this process serves (section 17), for a program
/// hosting a node through the C ABI: what it posts, and the acts on the
/// nodes of this process, until disposed — every connection shut, every
/// wait woken, once every post in flight has returned
/// (<see cref="ServedHandle"/>).
/// </summary>
public sealed class ServedNode : IDisposable
{
    // Where it listens fits this first: host:port, or a local endpoint's
    // path.
    private const int Endpoint = 256;

    private readonly ServedHandle _handle;

    internal ServedNode(ServedHandle handle)
    {
        _handle = handle;
        Address = NativeAnswer.Ask(
            handle,
            Endpoint,
            static (served, into, out length) => RuntimeExports.OperateServedAddress(
                served, into, (nuint)into.Length, out length),
            static (_, _, address) => Encoding.UTF8.GetString(address));
    }

    /// <summary>Where it listens: <c>host:port</c>, or the local endpoint's
    /// path.</summary>
    public string Address { get; }

    /// <summary>Post <paramref name="publication"/>, the text a publication
    /// file holds, as what the listener answers: every surface following is
    /// told when it differs from the last.</summary>
    public void Post(string publication)
    {
        Posted(RemoteFollows.Node, publication);
    }

    /// <summary>Post <paramref name="publication"/>, a cluster's gathered
    /// view as a publication file holds it, as what the listener answers to
    /// a surface asking for the cluster: from the first post it answers one,
    /// every surface following it told when it differs from the last; before
    /// it, it refuses as a node declaring no monitoring role does.</summary>
    public void PostCluster(string publication)
    {
        Posted(RemoteFollows.Cluster, publication);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _handle.Dispose();
    }

    // Disposed, a post is the caller's defect.
    private void Posted(RemoteFollows which, string publication)
    {
        ArgumentNullException.ThrowIfNull(publication);
        ObjectDisposedException.ThrowIf(_handle.IsClosed, this);

        XmipStatus status = which == RemoteFollows.Cluster
            ? RuntimeExports.OperatePostCluster(_handle, publication)
            : RuntimeExports.OperatePost(_handle, publication);

        if (status != XmipStatus.Ok)
        {
            throw new InvalidOperationException(
                $"the runtime answered a {which} post with {status}");
        }
    }
}
