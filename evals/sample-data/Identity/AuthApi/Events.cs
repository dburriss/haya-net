using System.Collections.Concurrent;

namespace Shop.Identity.AuthApi;

public abstract record AuthEvent(string UserId, DateTimeOffset At)
{
    public abstract string Name { get; }
}

public record SignedInEvent(string UserId, DateTimeOffset At, string Device, string Country) : AuthEvent(UserId, At)
{
    public override string Name => "identity.signed_in";
}

public record SignInFailedEvent(string UserId, DateTimeOffset At, string Reason) : AuthEvent(UserId, At)
{
    public override string Name => "identity.sign_in_failed";
}

public record PasswordChangedEvent(string UserId, DateTimeOffset At) : AuthEvent(UserId, At)
{
    public override string Name => "identity.password_changed";
}

public record SessionFamilyRevokedEvent(string UserId, DateTimeOffset At, string FamilyId) : AuthEvent(UserId, At)
{
    public override string Name => "identity.session_family_revoked";
}

public interface IAuthEventSink
{
    void Publish(AuthEvent evt);
}

/// <summary>Keeps the most recent events in memory. Used by the health endpoint and by tests.</summary>
public class RecentEventBuffer : IAuthEventSink
{
    private const int Capacity = 256;
    private readonly ConcurrentQueue<AuthEvent> _events = new();

    public void Publish(AuthEvent evt)
    {
        _events.Enqueue(evt);
        while (_events.Count > Capacity && _events.TryDequeue(out _)) { }
    }

    public IReadOnlyList<AuthEvent> Snapshot() => _events.ToArray();

    public int CountOf(string name) => _events.Count(e => e.Name == name);
}

public class EventFanout(IEnumerable<IAuthEventSink> sinks) : IAuthEventSink
{
    private readonly IReadOnlyList<IAuthEventSink> _sinks = sinks.ToList();

    public void Publish(AuthEvent evt)
    {
        foreach (var sink in _sinks)
        {
            try { sink.Publish(evt); }
            catch (InvalidOperationException) { /* one broken sink must not stop the others */ }
        }
    }
}
