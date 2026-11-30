namespace Shop.Identity.AuthApi;

/// <summary>Reads feature switches from the options so call sites do not depend on the options layout.</summary>
public class FeatureFlags(AuthOptions options)
{
    public bool StepUpEnabled => options.Features.StepUpChallenge;
    public bool HistoryEnabled => options.Features.PasswordHistory;
    public bool RiskScoringEnabled => options.Features.RiskScoring;
    public bool Md5FallbackEnabled => options.Features.LegacyMd5Fallback;

    public IReadOnlyDictionary<string, bool> All() => new Dictionary<string, bool>
    {
        ["step_up"] = StepUpEnabled,
        ["history"] = HistoryEnabled,
        ["risk"] = RiskScoringEnabled,
        ["md5_fallback"] = Md5FallbackEnabled,
    };
}
