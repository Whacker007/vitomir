// Copyright (c) 2026 Whacker007. Part of Vitomir, under the Vitomir Licence 1.0 (the repository's LICENSE).
// Free for noncommercial use, never to be sold, never shipped with the original game's files.
// The platform's network, the service a game reaches through the door (Vitomir's own). [Q272 (a)]
using System.Net;

namespace Vitomir.Platform.Net;

/// <summary>
/// The platform's network (<see cref="INetwork"/>): a transport (<see cref="NetPeer"/>) opened when a game asks, with the sealing, the
/// simulator (<see cref="NetSim"/>) and the trace (<see cref="NetTrace"/>) behind it.
/// </summary>
public sealed class Network : INetwork
{
    public INetPeer Open(int port = 0, Func<long>? clock = null, int? seed = null, INetTape? tape = null) => new NetPeer(port, clock, seed, tape);

    public string? Simulate(string? text) => NetSim.Configure(text);

    public string? Simulated => NetSim.Default?.ToString();

    public void Trace(string? folder, string heading)
    {
        if (folder is not null) NetTrace.Folder = folder;
        NetTrace.Heading = heading;
    }

    public IPEndPoint? ParseAddress(string text, int defaultPort = NetLimits.DefaultPort) => NetPeer.ParseAddress(text, defaultPort);

    public IConnector Connector => Connectors.Current;

    public byte[] Proof(string password, ReadOnlySpan<byte> binding) => PasswordProof.Make(password, binding);

    public bool Proves(string password, ReadOnlySpan<byte> binding, ReadOnlySpan<byte> proof) => PasswordProof.Holds(password, binding, proof);
}
