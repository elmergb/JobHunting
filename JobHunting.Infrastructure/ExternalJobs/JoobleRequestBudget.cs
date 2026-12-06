namespace JobHunting.Infrastructure.ExternalJobs;

// One shared budget per API process. A distributed deployment needs a shared quota store.
public sealed class JoobleRequestBudget(TimeProvider clock)
{
    private readonly object _gate = new();
    private DateOnly _day;
    private int _used;

    public bool TryReserve()
    {
        lock (_gate)
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (_day != today) { _day = today; _used = 0; }
            if (_used >= 100) return false;
            _used++; // Count attempted calls, including failed ones, conservatively.
            return true;
        }
    }

    public void ExhaustToday()
    {
        lock (_gate)
        {
            _day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            _used = 100;
        }
    }
}
