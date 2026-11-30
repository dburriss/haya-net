namespace Shop.Identity.ProfileApi;

/// <summary>The business rule for the short line a customer shows under their name.</summary>
public class TaglinePolicy
{
    public const int MaxLength = 120;

    public string? Enforce(string tagline) =>
        tagline.Length > MaxLength ? $"A tagline can hold at most {MaxLength} characters" : null;
}

/// <summary>The input check that keeps the form tidy on small screens.</summary>
public class TaglineFormCheck
{
    public const int MaxLength = 80;

    public string? Validate(string tagline) =>
        tagline.Length > MaxLength ? $"Keep it under {MaxLength} characters" : null;
}

public class ProfileTaglineEditor(TaglinePolicy policy, TaglineFormCheck form)
{
    public string? Save(string tagline) => policy.Enforce(tagline) ?? form.Validate(tagline);
}
