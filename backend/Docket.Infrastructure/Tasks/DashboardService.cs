using Docket.Application.Common;
using Docket.Application.Tasks;
using Docket.Domain.Tasks;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Tasks;

public sealed class DashboardService(
    DocketDbContext database,
    ICurrentUserService currentUser) : IDashboardService
{
    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("The current user is not authenticated.");

        IQueryable<TaskItem> tasks = database.Tasks;

        if (!currentUser.IsAdmin)
        {
            tasks = tasks.Where(task => task.OwnerId == userId);
        }

        var counts = await tasks
            .GroupBy(task => task.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Status, item => item.Count, cancellationToken);

        var todo = counts.GetValueOrDefault(TaskState.Todo);
        var inProgress = counts.GetValueOrDefault(TaskState.InProgress);
        var done = counts.GetValueOrDefault(TaskState.Done);

        return new DashboardSummary(todo, inProgress, done, todo + inProgress + done);
    }
}
