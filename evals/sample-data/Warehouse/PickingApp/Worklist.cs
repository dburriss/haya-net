namespace Shop.Warehouse.PickingApp;

/// <summary>Paging of the picker's task list on the handheld screen.</summary>
public static class WorklistPaging
{
    public const int PageSize = 24;

    public static int PageCount(int tasks) => (tasks + PageSize - 1) / PageSize;
}

/// <summary>Paging of the printable label sheets, which is a different layout from the screen.</summary>
public static class LabelSheetPaging
{
    public const int PageSize = 40;

    public static int SheetCount(int labels) => (labels + PageSize - 1) / PageSize;
}
