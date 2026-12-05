namespace Monstertacle.Multisession.Contracts;

/// <summary>Local facts for monitoring a running request. Neither fact confirms external termination.</summary>
public readonly record struct RequestCancellationStatus(RequestState State, bool CancellationRequested);
