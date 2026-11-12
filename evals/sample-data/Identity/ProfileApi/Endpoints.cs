namespace Shop.Identity.ProfileApi;

public static class ProfileEndpoints
{
    public static readonly string[] Routes = { "GET /profiles/{id}", "PUT /profiles/{id}" };

    public static async Task<(int Status, object Body)> GetProfile(ProfileApi api, string userId)
    {
        var view = await api.Get(userId);
        return view is null ? (404, new ErrorPayload("not_found", "No such profile")) : (200, ProfileMapper.ToSummary(view));
    }

    public static async Task<(int Status, UpdateResult Body)> PutProfile(ProfileApi api, string userId, ProfileUpdate body)
    {
        var result = await api.Update(userId, body);
        var status = result.Status switch
        {
            "saved" => 200,
            "conflict" => 409,
            "invalid" => 422,
            _ => 404,
        };
        return (status, result);
    }
}
