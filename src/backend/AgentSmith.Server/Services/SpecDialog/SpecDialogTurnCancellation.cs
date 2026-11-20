using System.Collections.Concurrent;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>The cancellable token for the design turn currently computing in each session.</summary>
public sealed class SpecDialogTurnCancellation
{
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new(StringComparer.Ordinal);

    public Lease Begin(string sessionId, CancellationToken parent)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(parent);
        if (!_running.TryAdd(sessionId, source))
        {
            source.Dispose();
            throw new InvalidOperationException($"A cancellable design turn already exists for session '{sessionId}'.");
        }
        return new Lease(this, sessionId, source);
    }

    public bool Cancel(string sessionId)
    {
        if (!_running.TryGetValue(sessionId, out var source)) return false;
        source.Cancel();
        return true;
    }

    private void End(string sessionId, CancellationTokenSource source)
    {
        _running.TryRemove(KeyValuePair.Create(sessionId, source));
        source.Dispose();
    }

    public sealed class Lease : IDisposable
    {
        private readonly SpecDialogTurnCancellation _owner;
        private readonly string _sessionId;
        private CancellationTokenSource? _source;

        internal Lease(SpecDialogTurnCancellation owner, string sessionId, CancellationTokenSource source)
        {
            _owner = owner; _sessionId = sessionId; _source = source;
        }

        public CancellationToken Token => _source?.Token ?? CancellationToken.None;

        public void Dispose()
        {
            var source = Interlocked.Exchange(ref _source, null);
            if (source is not null) _owner.End(_sessionId, source);
        }
    }
}
