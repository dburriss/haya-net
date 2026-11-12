namespace Shop.Catalog.ProductImporter;

public class ImportOptions
{
    public const string Section = "Import";

    public int WriteBatchSize { get; set; } = 200;
    public int MaxNameLength { get; set; } = 120;
    public int Retries { get; set; } = 3;
    public TimeSpan RetryPause { get; set; } = TimeSpan.FromSeconds(30);
}

public class HoldOptions
{
    public const string Section = "Hold";

    public TimeSpan ReviewWindow { get; set; } = TimeSpan.FromDays(7);
    public int MaxHeld { get; set; } = 1_000;
}

public class SftpOptions
{
    public const string Section = "Sftp";

    public string Host { get; set; } = "sftp.supplier.example";
    public int Port { get; set; } = 22;
    public string Folder { get; set; } = "/outbound";
}

public class ScheduleOptions
{
    public const string Section = "Schedule";

    public TimeOnly RunAt { get; set; } = new(6, 15);
    public string[] Feeds { get; set; } = { "main", "accessories" };
}

public class ProductImporterOptions
{
    public ImportOptions Import { get; set; } = new();
    public HoldOptions Hold { get; set; } = new();
    public SftpOptions Sftp { get; set; } = new();
    public ScheduleOptions Schedule { get; set; } = new();
}
