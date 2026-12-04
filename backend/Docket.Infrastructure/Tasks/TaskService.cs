using Docket.Application.Common;
using Docket.Application.Tasks;
using Docket.Domain.Tasks;
using Docket.Infrastructure.Identity;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Tasks;

public sealed class TaskService(
    DocketDbContext database,
    ICurrentUserService currentUser,
    TimeProvider clock) : ITaskService
{
    private bool IsAdmin => currentUser.IsAdmin;

    private Guid? UserId => currentUser.UserId;

    public async Task<PagedTasksResponse> ListAsync(TaskQueryRequest query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<TaskItem> tasks = database.Tasks.AsNoTracking();

        if (!IsAdmin)
        {
            tasks = tasks.Where(task => task.OwnerId == userId);
        }

        if (Enum.TryParse<TaskState>(query.Status, true, out var status) && Enum.IsDefined(status))
        {
            tasks = tasks.Where(task => task.Status == status);
        }

        if (Enum.TryParse<TaskPriority>(query.Priority, true, out var priority) && Enum.IsDefined(priority))
        {
            tasks = tasks.Where(task => task.Priority == priority);
        }

        if (query.CategoryId is Guid categoryId)
        {
            tasks = tasks.Where(task => task.CategoryId == categoryId);
        }

        if (query.AssigneeId is Guid assigneeId)
        {
            if (!IsAdmin && assigneeId != userId)
            {
                return new PagedTasksResponse([], page, pageSize, 0);
            }

            tasks = tasks.Where(task => task.AssigneeId == assigneeId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            tasks = tasks.Where(task =>
                task.Title.Contains(term) ||
                (task.Description != null && task.Description.Contains(term)));
        }

        if (query.DueFrom is DateTimeOffset dueFrom)
        {
            tasks = tasks.Where(task => task.DueDateUtc >= dueFrom);
        }

        if (query.DueTo is DateTimeOffset dueTo)
        {
            tasks = tasks.Where(task => task.DueDateUtc <= dueTo);
        }

        tasks = ApplySort(tasks, query.SortBy, query.SortDir);

        var totalCount = await tasks.CountAsync(cancellationToken);
        var items = await tasks
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var assignees = await LoadUsersAsync(
            items.Where(task => task.AssigneeId is not null).Select(task => task.AssigneeId!.Value),
            cancellationToken);
        var categories = await LoadCategoriesAsync(
            items.Where(task => task.CategoryId is not null).Select(task => task.CategoryId!.Value),
            cancellationToken);

        return new PagedTasksResponse(
            items.Select(task => Map(task, assignees, categories)).ToList(),
            page,
            pageSize,
            totalCount);
    }

    public async Task<TaskResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var task = await database.Tasks.AsNoTracking().FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (task is null)
        {
            return null;
        }

        var assignees = await LoadUsersAsync(
            task.AssigneeId is null ? [] : [task.AssigneeId.Value],
            cancellationToken);
        var categories = await LoadCategoriesAsync(
            task.CategoryId is null ? [] : [task.CategoryId.Value],
            cancellationToken);

        return Map(task, assignees, categories);
    }

    public async Task<TaskMutationResult> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var assignee = await ResolveAssigneeAsync(request.AssigneeId, userId, cancellationToken);
        if (assignee is not null)
        {
            return assignee;
        }

        var category = await ResolveCategoryAsync(request.CategoryId, userId, cancellationToken);
        if (category is not null)
        {
            return category;
        }

        var now = clock.GetUtcNow();
        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            OwnerId = userId,
            Title = request.Title.Trim(),
            Description = request.Description,
            Status = ParseState(request.Status),
            Priority = ParsePriority(request.Priority),
            CategoryId = request.CategoryId,
            AssigneeId = request.AssigneeId,
            DueDateUtc = request.DueDateUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        database.Tasks.Add(task);
        await database.SaveChangesAsync(cancellationToken);

        return await ReloadAsync(task.Id, cancellationToken);
    }

    public async Task<TaskMutationResult> UpdateAsync(
        Guid id,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var task = await database.Tasks.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (task is null)
        {
            return TaskMutationResult.NotFound();
        }

        var assignee = await ResolveAssigneeAsync(request.AssigneeId, task.OwnerId, cancellationToken);
        if (assignee is not null)
        {
            return assignee;
        }

        var category = await ResolveCategoryAsync(request.CategoryId, task.OwnerId, cancellationToken);
        if (category is not null)
        {
            return category;
        }

        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            return TaskMutationResult.Invalid("invalid_row_version");
        }

        var state = ParseState(request.Status);
        task.Title = request.Title.Trim();
        task.Description = request.Description;
        task.Status = state;
        task.Priority = ParsePriority(request.Priority);
        task.CategoryId = request.CategoryId;
        task.AssigneeId = request.AssigneeId;
        task.DueDateUtc = request.DueDateUtc;

        if (state == TaskState.Done && task.CompletedAtUtc is null)
        {
            task.CompletedAtUtc = clock.GetUtcNow();
        }
        else if (state != TaskState.Done)
        {
            task.CompletedAtUtc = null;
        }

        task.UpdatedAtUtc = clock.GetUtcNow();
        database.Entry(task).Property(item => item.RowVersion).OriginalValue = rowVersion;

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TaskMutationResult.Conflict();
        }

        return await ReloadAsync(task.Id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var task = await database.Tasks.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (task is null)
        {
            return false;
        }

        task.DeletedAtUtc = clock.GetUtcNow();
        task.UpdatedAtUtc = clock.GetUtcNow();
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<TaskMutationResult> ReloadAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await database.Tasks.AsNoTracking().FirstAsync(item => item.Id == id, cancellationToken);
        var assignees = await LoadUsersAsync(
            task.AssigneeId is null ? [] : [task.AssigneeId.Value],
            cancellationToken);
        var categories = await LoadCategoriesAsync(
            task.CategoryId is null ? [] : [task.CategoryId.Value],
            cancellationToken);

        return TaskMutationResult.Updated(Map(task, assignees, categories));
    }

    private async Task<Dictionary<Guid, ApplicationUser>> LoadUsersAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await database.Users
            .AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, cancellationToken);
    }

    private async Task<Dictionary<Guid, TaskCategory>> LoadCategoriesAsync(
        IEnumerable<Guid> categoryIds,
        CancellationToken cancellationToken)
    {
        var ids = categoryIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await database.Categories
            .AsNoTracking()
            .Where(category => ids.Contains(category.Id))
            .ToDictionaryAsync(category => category.Id, cancellationToken);
    }

    private async Task<TaskMutationResult?> ResolveAssigneeAsync(
        Guid? assigneeId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (assigneeId is not Guid assignee)
        {
            return null;
        }

        if (!IsAdmin && assignee != ownerId)
        {
            return TaskMutationResult.Invalid("invalid_assignee");
        }

        if (!await database.Users.AnyAsync(user => user.Id == assignee, cancellationToken))
        {
            return TaskMutationResult.Invalid("invalid_assignee");
        }

        return null;
    }

    private async Task<TaskMutationResult?> ResolveCategoryAsync(
        Guid? categoryId,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (categoryId is not Guid category)
        {
            return null;
        }

        if (!await database.Categories.AnyAsync(
                item => item.Id == category && item.OwnerId == ownerId,
                cancellationToken))
        {
            return TaskMutationResult.Invalid("invalid_category");
        }

        return null;
    }

    private IQueryable<TaskItem> ApplySort(
        IQueryable<TaskItem> tasks,
        string? sortBy,
        string? sortDir)
    {
        var descending = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);

        return (sortBy ?? "createdAt").ToLowerInvariant() switch
        {
            "title" => descending ? tasks.OrderByDescending(task => task.Title) : tasks.OrderBy(task => task.Title),
            "priority" => descending
                ? tasks.OrderByDescending(task => task.Priority)
                : tasks.OrderBy(task => task.Priority),
            "duedate" => descending
                ? tasks.OrderByDescending(task => task.DueDateUtc)
                : tasks.OrderBy(task => task.DueDateUtc),
            "status" => descending ? tasks.OrderByDescending(task => task.Status) : tasks.OrderBy(task => task.Status),
            _ => descending
                ? tasks.OrderByDescending(task => task.CreatedAtUtc)
                : tasks.OrderBy(task => task.CreatedAtUtc)
        };
    }

    private Guid RequireUserId()
        => UserId ?? throw new InvalidOperationException("The current user is not authenticated.");

    private static TaskState ParseState(string? value)
        => Enum.TryParse<TaskState>(value, true, out var state) && Enum.IsDefined(state)
            ? state
            : TaskState.Todo;

    private static TaskPriority ParsePriority(string? value)
        => Enum.TryParse<TaskPriority>(value, true, out var priority) && Enum.IsDefined(priority)
            ? priority
            : TaskPriority.Medium;

    private static TaskResponse Map(
        TaskItem task,
        IReadOnlyDictionary<Guid, ApplicationUser> assignees,
        IReadOnlyDictionary<Guid, TaskCategory> categories)
    {
        var assignee = task.AssigneeId is null ? null : assignees.GetValueOrDefault(task.AssigneeId.Value);
        var category = task.CategoryId is null ? null : categories.GetValueOrDefault(task.CategoryId.Value);

        return new TaskResponse(
            task.Id,
            task.Title,
            task.Description,
            task.Status.ToString(),
            task.Priority.ToString(),
            task.CategoryId,
            category?.Name,
            task.AssigneeId,
            assignee?.Email,
            assignee?.DisplayName,
            task.DueDateUtc,
            task.CompletedAtUtc,
            task.CreatedAtUtc,
            task.UpdatedAtUtc,
            Convert.ToBase64String(task.RowVersion));
    }
}
