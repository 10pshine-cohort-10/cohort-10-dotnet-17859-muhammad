namespace Docket.Application.Tasks;

public sealed record DashboardSummary(int Todo, int InProgress, int Done, int Total);

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken);
}
