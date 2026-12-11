using Haya;

namespace Orders.Api;

public class Program
{
    public static void Main(string[] args)
    {
        // Orders API: ASP.NET Core web API for the web shop
        new Startup().Configure();
    }
}
