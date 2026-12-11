namespace Shipping.Domain;

public class ShippingAddressValidator
{
    // Checks the required fields are present. Plain input validation.
    public bool IsValid(Address a) =>
        !string.IsNullOrWhiteSpace(a.Street) && !string.IsNullOrWhiteSpace(a.City) && !string.IsNullOrWhiteSpace(a.PostalCode);
}
