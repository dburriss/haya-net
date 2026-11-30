namespace Shop.Analytics.ReportingUi;

public abstract class ReportingException(string message) : Exception(message)
{
    public abstract int HttpStatus { get; }
}

public sealed class ForbiddenReportException(string user, string dashboard)
    : ReportingException($"{user} may not open {dashboard}")
{
    public override int HttpStatus => 403;
}

public sealed class InvalidFilterException(string problem) : ReportingException(problem)
{
    public override int HttpStatus => 422;
}

public sealed class UnsafeSqlException(string reason) : ReportingException($"Query refused: {reason}")
{
    public override int HttpStatus => 400;
}

public sealed class ExportDisabledException() : ReportingException("CSV export is switched off")
{
    public override int HttpStatus => 404;
}
