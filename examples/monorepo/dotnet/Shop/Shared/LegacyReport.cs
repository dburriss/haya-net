namespace Shop.Shared;

// No attribute and nothing reaches it: no app's classes use it, so it belongs to no app. The project declares three apps, so the
// types that no app reaches are counted apart, as "unplaced" (ADR038).
public class LegacyReport
{
    public int Rows(IEnumerable<string> lines)
    {
        var count = 0;
        foreach (var line in lines)
        {
            if (line.Length > 0)
            {
                count++;
            }
        }
        return count;
    }
}
