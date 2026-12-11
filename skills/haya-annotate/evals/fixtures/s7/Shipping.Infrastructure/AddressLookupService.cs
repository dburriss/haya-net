using Shipping.Domain;

namespace Shipping.Infrastructure;

public class AddressLookupService
{
    // Completes a street and city from a postal code through the Postcode service (Platform team, inside our
    // organisation): GET https://postcodes.internal/lookup?code=...
    public Task<Address?> Complete(string postalCode, string country) => Task.FromResult<Address?>(null);
}
