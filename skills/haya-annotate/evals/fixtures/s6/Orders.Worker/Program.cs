using Haya;

namespace Orders.Worker;

public class Program
{
    public static void Main()
    {
        // Orders Worker: .NET worker service that confirms orders
        new Startup().Configure();
    }
}
