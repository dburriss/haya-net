namespace Shop.Shipping.CarrierGateway;

/// <summary>Settings bound from the "Carriers" section of appsettings.json.</summary>
public class CarrierOptions
{
    public const string SectionName = "Carriers";

    public CarrierEndpoint Dhl { get; set; } = new() { BaseAddress = "https://api-sandbox.dhl.example/", TimeoutSeconds = 10 };

    public CarrierEndpoint PostNl { get; set; } = new() { BaseAddress = "https://api-sandbox.postnl.example/", TimeoutSeconds = 6 };

    public LabelOptions Labels { get; set; } = new();

    public RateOptions Rates { get; set; } = new();

    public CarrierFlags Flags { get; set; } = new();
}

public class CarrierEndpoint
{
    public string BaseAddress { get; set; } = "";

    public int TimeoutSeconds { get; set; } = 10;

    public string ApiKeyName { get; set; } = "carrier-api-key";
}

public class LabelOptions
{
    public int CacheDays { get; set; } = 5;

    public string Format { get; set; } = "PDF";

    public int PageWidthMm { get; set; } = 100;
}

public class RateOptions
{
    public decimal FuelSurchargePercent { get; set; } = 6.5m;

    public decimal RemoteAreaSurcharge { get; set; } = 3.75m;

    public int VolumetricDivisor { get; set; } = 4000;
}

public class CarrierFlags
{
    public bool PreferPostNlForLightParcels { get; set; }

    public bool ValidatePostalCodes { get; set; } = true;

    public bool StoreRawCarrierReplies { get; set; }
}
