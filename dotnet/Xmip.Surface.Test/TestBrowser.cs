using System.Net;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xmip.Operate;
using Xmip.Surface.Relay;

namespace Xmip.Surface.Test;

/// <summary>
/// The browsers <see cref="BrowserCallerTest"/> asks as: the certificates the
/// test authority issues them, the requests they make over sessions the
/// runtime took, and the circuits those open. What it opened ends with it.
/// </summary>
internal sealed class TestBrowser : IDisposable
{
    private readonly TestAuthority _authority = new("browser-caller");

    // Sessions, certificates and circuits, in the order they opened.
    private readonly List<IDisposable> _opened = [];

    public void Dispose()
    {
        _opened.Reverse();
        _opened.ForEach(one => one.Dispose());
        _authority.Dispose();
    }

    /// <summary>A session the runtime took from <paramref name="certificate"/>.</summary>
    public ProvenSession Session(X509Certificate2? certificate)
    {
        return Opened(new ProvenSession(_authority, certificate));
    }

    // A request as it reaches the web host over a session the runtime took,
    // its connection carrying the caller the runtime's gate proved for the
    // certificate, and its user proved by the host's middleware.
    public DefaultHttpContext Request(IPAddress from, X509Certificate2? certificate)
    {
        ProvenSession session = Session(certificate);
        DefaultHttpContext context = new();
        context.Connection.RemoteIpAddress = from;
        context.Connection.ClientCertificate = certificate;
        context.Features.Set(new ProvenConnection(session.Session.Caller));
        ProvenCaller.Prove(context);

        return context;
    }

    // A caller the runtime proved for a certificate called name, held for
    // the test's life.
    public HeldCaller Held(string name)
    {
        return Session(Certificate(name)).Session.Caller
            ?? throw new InvalidOperationException("the runtime proved no one");
    }

    // The caller of the circuit that request opened, resolved as a screen
    // resolves it: the web host's registration, the authentication state
    // Blazor hands the circuit from the request's user; the circuit lasts
    // the test.
    public RoleContext Circuit(IConfiguration configuration, HttpContext request)
    {
        (RoleContext caller, IServiceScope circuit) = Scoped(configuration, request);
        Opened(circuit);

        return caller;
    }

    public (RoleContext Caller, IServiceScope Circuit) Scoped(
        IConfiguration configuration, HttpContext request)
    {
        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
        services.AddXmipProvenCaller();

        ServiceProvider provider = Opened(services.BuildServiceProvider());
        IServiceScope circuit = provider.CreateScope();
        ((IHostEnvironmentAuthenticationStateProvider)circuit.ServiceProvider
            .GetRequiredService<AuthenticationStateProvider>())
            .SetAuthenticationState(Task.FromResult(new AuthenticationState(request.User)));

        return (circuit.ServiceProvider.GetRequiredService<RoleContext>(), circuit);
    }

    public static IConfiguration Configured(params (string Key, string Value)[] pairs)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(pairs.Select(pair =>
                new KeyValuePair<string, string?>(pair.Key, pair.Value)))
            .Build();
    }

    // A client certificate the test authority issued for name, as a client
    // presents it.
    public X509Certificate2 Certificate(string name)
    {
        return Opened(ProvenSession.Presentable(_authority.Client(name)));
    }

    public RoleContext Kept(RoleContext context)
    {
        return Opened(context);
    }

    public T Opened<T>(T one)
        where T : IDisposable
    {
        _opened.Add(one);
        return one;
    }
}
