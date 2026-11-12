namespace Shop.Ordering.CheckoutApi;

public enum SessionState
{
    Opened,
    Validated,
    Scored,
    ChallengePending,
    Charging,
    Charged,
    Failed,
    Abandoned
}

/// <summary>Allowed moves of a checkout session. Anything not listed is a bug in the caller.</summary>
public static class SessionTransitions
{
    private static readonly Dictionary<SessionState, SessionState[]> Allowed = new()
    {
        [SessionState.Opened] = [SessionState.Validated, SessionState.Failed, SessionState.Abandoned],
        [SessionState.Validated] = [SessionState.Scored, SessionState.Charging, SessionState.Failed, SessionState.Abandoned],
        [SessionState.Scored] = [SessionState.ChallengePending, SessionState.Charging, SessionState.Failed],
        [SessionState.ChallengePending] = [SessionState.Charging, SessionState.Failed, SessionState.Abandoned],
        [SessionState.Charging] = [SessionState.Charged, SessionState.Failed],
        [SessionState.Charged] = [],
        [SessionState.Failed] = [],
        [SessionState.Abandoned] = []
    };

    public static bool CanMove(SessionState from, SessionState to) => Allowed[from].Contains(to);

    public static bool IsTerminal(SessionState state) => Allowed[state].Length == 0;
}

public class CheckoutSession(string basketId, DateTimeOffset openedAt)
{
    private readonly List<(SessionState State, DateTimeOffset At)> _history = [(SessionState.Opened, openedAt)];

    public string BasketId { get; } = basketId;
    public SessionState State => _history[^1].State;
    public DateTimeOffset OpenedAt { get; } = openedAt;
    public IReadOnlyList<(SessionState State, DateTimeOffset At)> History => _history;

    public void MoveTo(SessionState next, DateTimeOffset at)
    {
        if (!SessionTransitions.CanMove(State, next))
            throw new CheckoutException($"A {State} session cannot become {next}", "bad_transition");
        _history.Add((next, at));
    }

    public TimeSpan Age(DateTimeOffset now) => now - OpenedAt;
}

/// <summary>Holds live sessions and drops the ones nobody finished.</summary>
public class SessionBook(TimeSpan idleLimit, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, CheckoutSession> _sessions = new();

    public CheckoutSession Open(string basketId)
    {
        if (_sessions.TryGetValue(basketId, out var existing) && !SessionTransitions.IsTerminal(existing.State)) return existing;
        var session = new CheckoutSession(basketId, clock());
        _sessions[basketId] = session;
        return session;
    }

    public CheckoutSession? Find(string basketId) => _sessions.GetValueOrDefault(basketId);

    public IReadOnlyList<string> Expire()
    {
        var now = clock();
        var stale = _sessions.Values.Where(s => !SessionTransitions.IsTerminal(s.State) && s.History[^1].At + idleLimit < now).ToList();
        foreach (var s in stale) s.MoveTo(SessionState.Abandoned, now);
        return stale.Select(s => s.BasketId).ToList();
    }
}
