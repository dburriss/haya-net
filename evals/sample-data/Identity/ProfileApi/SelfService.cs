namespace Shop.Identity.ProfileApi;

/// <summary>Which profile fields may be changed, and by whom.</summary>
public static class EditableFields
{
    public static readonly string[] ByCustomer =
        ["display_name", "tagline", "locale", "timezone", "marketing_opt_in", "avatar"];

    public static readonly string[] ByStaff =
    [
        "display_name", "tagline", "locale", "timezone", "marketing_opt_in", "avatar",
        "email", "phone", "date_of_birth", "account_status", "support_notes"
    ];

    public static bool CustomerMayEdit(string field) => ByCustomer.Contains(field, StringComparer.Ordinal);

    public static bool StaffMayEdit(string field) => ByStaff.Contains(field, StringComparer.Ordinal);
}
