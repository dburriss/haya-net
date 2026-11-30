namespace Shop.Analytics.ReportingUi;

/// <summary>Paging of tabular report results on screen.</summary>
public static class ReportPaging
{
    public const int PageSize = 100;

    public static int PageCount(int rows) => (rows + PageSize - 1) / PageSize;
}
