namespace Shipping.Api;

public class Program
{
    public static void Main(string[] args)
    {
        // Shipping API: ASP.NET Core web API for creating and tracking shipments
        new Startup().Configure();
    }
}
