#pragma warning disable CA2000 // The session under test owns its client and peer.

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

/// <summary>
/// A loopback HTTP/2 peer that answers the client's real gRPC transport. It records
/// the exact bytes of every call and implements no MP behavior, so it needs neither
/// a Briosa server nor SpatialAnalyzer.
/// </summary>
internal sealed class PortableGrpcPeer : IAsyncDisposable
{
    private const string Discovery = "/briosa.DiscoveryService/";
    private const string SdkLifecycle = "/briosa.SpatialAnalyzerSdkLifecycle/";
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<PeerCall> _calls = new();
    private readonly Transport.CompatibilityContract _contract;

    private PortableGrpcPeer(uint major, uint revision)
    {
        _contract = new Transport.CompatibilityContract { Major = major, Revision = revision };
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
            options.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http2));
        _app = builder.Build();
        _app.Run(AnswerAsync);
    }

    public Uri Address => new(_app.Services.GetRequiredService<IServer>()
        .Features.Get<IServerAddressesFeature>()!.Addresses.Single());

    /// <summary>Gets the MP calls received, in order.</summary>
    public IReadOnlyList<PeerCall> Operations =>
        [.. _calls.Where(call => !call.Path.StartsWith(Discovery, StringComparison.Ordinal) &&
            !call.Path.StartsWith(SdkLifecycle, StringComparison.Ordinal))];

    /// <summary>Gets every path called, in order.</summary>
    public IReadOnlyList<string> Paths => [.. _calls.Select(call => call.Path)];

    /// <summary>Gets or sets the answer to each MP call.</summary>
    public PeerReply Reply { get; set; } = new();

    public static async Task<PortableGrpcPeer> StartAsync(uint major = 4, uint revision = 1)
    {
        var peer = new PortableGrpcPeer(major, revision);
        await peer._app.StartAsync().ConfigureAwait(false);
        return peer;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task AnswerAsync(HttpContext context)
    {
        using var body = new MemoryStream();
        await context.Request.Body.CopyToAsync(body).ConfigureAwait(false);
        var path = context.Request.Path.Value!;
        _calls.Enqueue(new PeerCall(path, body.ToArray()[5..]));
        var reply = path switch
        {
            Discovery + "GetServerInfo" => new PeerReply { Message = ServerInfo() },
            Discovery + "ListCapabilities" => new PeerReply { Message = Capabilities() },
            SdkLifecycle + "StartSpatialAnalyzerSdk" => new PeerReply
            {
                Message = new Transport.StartSpatialAnalyzerSdkResponse { State = Sdk(connected: false) },
            },
            SdkLifecycle + "ConnectToSpatialAnalyzer" => new PeerReply
            {
                Message = new Transport.ConnectToSpatialAnalyzerResponse { State = Sdk(connected: true) },
            },
            SdkLifecycle + "StopSpatialAnalyzerSdk" => new PeerReply
            {
                Message = new Transport.StopSpatialAnalyzerSdkResponse
                {
                    State = new Transport.SpatialAnalyzerSdkLifecycleState
                    {
                        StateRevision = 3,
                        SdkState = Transport.SpatialAnalyzerSdkState.Stopped,
                        ConnectionState = Transport.SpatialAnalyzerConnectionState.Disconnected,
                        ExecutionReadinessState = Transport.SpatialAnalyzerExecutionReadinessState.Unverified,
                        RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.NotRequired,
                    },
                },
            },
            _ => Reply,
        };
        if (reply.LoseConnection)
        {
            context.Abort();
            return;
        }

        context.Response.ContentType = "application/grpc";
        context.Response.DeclareTrailer("grpc-status");
        if (reply.Message is { } message)
        {
            var payload = message.ToByteArray();
            var frame = new byte[payload.Length + 5];
            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), payload.Length);
            payload.CopyTo(frame, 5);
            await context.Response.Body.WriteAsync(frame).ConfigureAwait(false);
        }

        if (reply.Error is { } error)
        {
            context.Response.AppendTrailer("briosa-operation-error-bin", Convert.ToBase64String(error.ToByteArray()));
        }

        context.Response.AppendTrailer("grpc-status", ((int)reply.Status).ToString(CultureInfo.InvariantCulture));
    }

    private Transport.GetServerInfoResponse ServerInfo() => new()
    {
        Version = new Transport.VersionCoordinates
        {
            BriosaVersion = Transport.BriosaProtocolIdentity.BriosaVersion,
            SourceRevision = Transport.BriosaProtocolIdentity.SourceRevision,
            ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
            SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
        },
        WorkerState = Transport.WorkerRuntimeState.Ready,
        SpatialAnalyzerConnectionState = Transport.SpatialAnalyzerConnectionState.Connected,
        SpatialAnalyzerExecutionReadinessState = Transport.SpatialAnalyzerExecutionReadinessState.ExecutionReady,
        ReadyForMp = true,
        TargetIsolationMode = Transport.TargetIsolationMode.SingleTenant,
        Compatibility = _contract,
    };

    private static Transport.ListCapabilitiesResponse Capabilities() => new()
    {
        ProtocolPackage = Transport.BriosaProtocolIdentity.ProtocolPackage,
        SpatialAnalyzerTarget = Transport.BriosaProtocolIdentity.SpatialAnalyzerTarget,
        AdmissionProfile = "standard",
        PolicyFingerprint = "sha256:" + new string('a', 64),
    };

    private static Transport.SpatialAnalyzerSdkLifecycleState Sdk(bool connected) => new()
    {
        StateRevision = connected ? 2UL : 1UL,
        SdkGeneration = 1,
        SdkState = connected ? Transport.SpatialAnalyzerSdkState.Ready : Transport.SpatialAnalyzerSdkState.Running,
        ConnectionState = connected
            ? Transport.SpatialAnalyzerConnectionState.Connected
            : Transport.SpatialAnalyzerConnectionState.Disconnected,
        ExecutionReadinessState = connected
            ? Transport.SpatialAnalyzerExecutionReadinessState.ExecutionReady
            : Transport.SpatialAnalyzerExecutionReadinessState.Unverified,
        ReadyForMp = connected,
        RecoveryState = Transport.SpatialAnalyzerSdkRecoveryState.NotRequired,
    };
}

/// <summary>One call as the peer received it: its path and protobuf bytes.</summary>
internal sealed record PeerCall(string Path, byte[] Message)
{
    /// <summary>Gets the top-level field numbers present on the wire, in order.</summary>
    public IReadOnlyList<int> FieldNumbers()
    {
        var fields = new List<int>();
        using var input = new CodedInputStream(Message);
        for (var tag = input.ReadTag(); tag != 0; tag = input.ReadTag())
        {
            fields.Add(WireFormat.GetTagFieldNumber(tag));
            input.SkipLastField();
        }

        return fields;
    }

    /// <summary>Gets the bytes of each occurrence of a length-delimited field, in order.</summary>
    public IReadOnlyList<byte[]> Payloads(int field)
    {
        var payloads = new List<byte[]>();
        using var input = new CodedInputStream(Message);
        for (var tag = input.ReadTag(); tag != 0; tag = input.ReadTag())
        {
            if (WireFormat.GetTagFieldNumber(tag) == field)
            {
                payloads.Add(input.ReadBytes().ToByteArray());
            }
            else
            {
                input.SkipLastField();
            }
        }

        return payloads;
    }
}

/// <summary>How the peer answers one MP call.</summary>
internal sealed record PeerReply
{
    public IMessage? Message { get; init; }
    public StatusCode Status { get; init; }
    public Transport.OperationError? Error { get; init; }
    public bool LoseConnection { get; init; }
}

/// <summary>A started client on its production gRPC transport, connected to a peer.</summary>
internal sealed class PeerSession : IAsyncDisposable
{
    private PeerSession(PortableGrpcPeer peer, BriosaClient client) => (Peer, Client) = (peer, client);

    public static BriosaStartOptions Options { get; } = new() { LaunchSpatialAnalyzer = false };

    public PortableGrpcPeer Peer { get; }
    public BriosaClient Client { get; }
    public BriosaInstrumentOperations Instruments => Client.InstrumentOperations;

    public static BriosaClient CreateClient(PortableGrpcPeer peer) =>
        new(new BriosaClientOptions(), new PeerLauncher(peer.Address), new GrpcClientTransportFactory());

    public static async Task<PeerSession> StartAsync()
    {
        var peer = await PortableGrpcPeer.StartAsync().ConfigureAwait(false);
        var session = new PeerSession(peer, CreateClient(peer));
        await session.Client.StartAsync(Options).ConfigureAwait(false);
        return session;
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync().ConfigureAwait(false);
        await Peer.DisposeAsync().ConfigureAwait(false);
    }

    private sealed class PeerLauncher(Uri address) : IBriosaServerLauncher
    {
        public Task<IOwnedBriosaServer> LaunchAsync(BriosaLoggingOptions? logging, CancellationToken cancellationToken) =>
            Task.FromResult<IOwnedBriosaServer>(new PeerServer(address));
    }

    private sealed class PeerServer(Uri address) : IOwnedBriosaServer
    {
        public Uri Address { get; } = address;
        public bool HasExited => false;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
