using Docket.Application.Common;
using Docket.Application.Notifications;
using Docket.Application.Tasks;
using Docket.Domain.Tasks;
using Docket.Infrastructure.Identity;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Tasks;

public sealed class TaskService(
    DocketDbContext database,
    ICurrentUserService currentUser,
    IRealtimeNotifier realtime,
    INotificationPublisher notifications,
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

        if (task.AssigneeId is Guid assignedUserId && assignedUserId != userId)
        {
            await notifications.PublishTaskAssignedAsync(
                assignedUserId,
                task.Id,
                task.Title,
                await GetDisplayNameAsync(userId, cancellationToken),
                cancellationToken);
        }

        await PublishTaskEventAsync(
            task.OwnerId,
            task.AssigneeId,
            task.Id,
            RealtimeEvents.TaskCreated,
            cancellationToken);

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

        var previousAssigneeId = task.AssigneeId;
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

        if (task.AssigneeId is Guid assignedUserId &&
            assignedUserId != previousAssigneeId &&
            assignedUserId != task.OwnerId)
        {
            await notifications.PublishTaskAssignedAsync(
                assignedUserId,
                task.Id,
                task.Title,
                await GetDisplayNameAsync(userId, cancellationToken),
                cancellationToken);
        }

        await PublishTaskEventAsync(
            task.OwnerId,
            task.AssigneeId,
            task.Id,
            RealtimeEvents.TaskUpdated,
            cancellationToken);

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

        await PublishTaskEventAsync(
            task.OwnerId,
            task.AssigneeId,
            task.Id,
            RealtimeEvents.TaskDeleted,
            cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<TaskCommentResponse>?> GetCommentsAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        if (!await database.Tasks.AnyAsync(
                item => item.Id == id && (IsAdmin || item.OwnerId == userId),
                cancellationToken))
        {
            return null;
        }

        var comments = await database.Comments
            .AsNoTracking()
            .Where(comment => comment.TaskId == id)
            .OrderBy(comment => comment.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var authors = await LoadUsersAsync(
            comments.Select(comment => comment.AuthorId),
            cancellationToken);

        return comments
            .Select(comment => new TaskCommentResponse(
                comment.Id,
                comment.TaskId,
                authors.GetValueOrDefault(comment.AuthorId)?.Email ?? string.Empty,
                authors.GetValueOrDefault(comment.AuthorId)?.DisplayName,
                comment.Body,
                comment.CreatedAtUtc))
            .ToList();
    }

    public async Task<TaskCommentResponse?> AddCommentAsync(
        Guid id,
        string body,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var task = await database.Tasks.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (task is null)
        {
            return null;
        }

        var comment = new TaskComment
        {
            Id = Guid.NewGuid(),
            TaskId = id,
            AuthorId = userId,
            Body = body.Trim(),
            CreatedAtUtc = clock.GetUtcNow()
        };

        database.Comments.Add(comment);
        await database.SaveChangesAsync(cancellationToken);

        await PublishTaskEventAsync(
            task.OwnerId,
            task.AssigneeId,
            task.Id,
            RealtimeEvents.TaskUpdated,
            cancellationToken);

        var authors = await LoadUsersAsync([userId], cancellationToken);
        var author = authors.GetValueOrDefault(userId);

        return new TaskCommentResponse(
            comment.Id,
            comment.TaskId,
            author?.Email ?? string.Empty,
            author?.DisplayName,
            comment.Body,
            comment.CreatedAtUtc);
    }

    public async Task<TaskMutationResult> DuplicateAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var source = await database.Tasks.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (source is null)
        {
            return TaskMutationResult.NotFound();
        }

        Guid? categoryId = source.CategoryId;
        if (categoryId is Guid cid &&
            !await database.Categories.AnyAsync(
                category => category.Id == cid && category.OwnerId == userId,
                cancellationToken))
        {
            categoryId = null;
        }

        Guid? assigneeId = source.AssigneeId;
        if (assigneeId is Guid aid &&
            (!IsAdmin && aid != userId ||
             !await database.Users.AnyAsync(user => user.Id == aid, cancellationToken)))
        {
            assigneeId = null;
        }

        var now = clock.GetUtcNow();
        var copy = new TaskItem
        {
            Id = Guid.NewGuid(),
            OwnerId = userId,
            Title = $"{source.Title} (copy)",
            Description = source.Description,
            Status = TaskState.Todo,
            Priority = source.Priority,
            CategoryId = categoryId,
            AssigneeId = assigneeId,
            DueDateUtc = source.DueDateUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        database.Tasks.Add(copy);
        await database.SaveChangesAsync(cancellationToken);

        await PublishTaskEventAsync(
            copy.OwnerId,
            copy.AssigneeId,
            copy.Id,
            RealtimeEvents.TaskCreated,
            cancellationToken);

        return await ReloadAsync(copy.Id, cancellationToken);
    }

    public async Task<BulkTasksResult> BulkAsync(BulkTasksRequest request, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var ids = request.Ids.Distinct().ToList();

        if (ids.Count == 0 || !string.Equals(request.Action, "complete", StringComparison.OrdinalIgnoreCase) && !string.Equals(request.Action, "delete", StringComparison.OrdinalIgnoreCase))
        {
            return new BulkTasksResult(0, 0);
        }

        var now = clock.GetUtcNow();
        var tasks = await database.Tasks
            .Where(item => ids.Contains(item.Id) && (IsAdmin || item.OwnerId == userId))
            .ToListAsync(cancellationToken);

        var updated = 0;
        var deleted = 0;

        foreach (var task in tasks)
        {
            if (string.Equals(request.Action, "complete", StringComparison.OrdinalIgnoreCase))
            {
                if (task.Status != TaskState.Done)
                {
                    task.Status = TaskState.Done;
                    task.CompletedAtUtc = now;
                    task.UpdatedAtUtc = now;
                    updated++;
                }
            }
            else if (task.DeletedAtUtc is null)
            {
                task.DeletedAtUtc = now;
                task.UpdatedAtUtc = now;
                deleted++;
            }
        }

        await database.SaveChangesAsync(cancellationToken);

        var eventName = string.Equals(request.Action, "delete", StringComparison.OrdinalIgnoreCase)
            ? RealtimeEvents.TaskDeleted
            : RealtimeEvents.TaskUpdated;

        foreach (var task in tasks)
        {
            await PublishTaskEventAsync(
                task.OwnerId,
                task.AssigneeId,
                task.Id,
                eventName,
                cancellationToken);
        }

        return new BulkTasksResult(updated, deleted);
    }

    private async Task PublishTaskEventAsync(
        Guid ownerId,
        Guid? assigneeId,
        Guid taskId,
        string eventName,
        CancellationToken cancellationToken)
    {
        var payload = new { taskId };

        await realtime.NotifyUserAsync(ownerId, eventName, payload, cancellationToken);

        if (assigneeId is Guid assignee && assignee != ownerId)
        {
            await realtime.NotifyUserAsync(assignee, eventName, payload, cancellationToken);
        }
    }

    private async Task<string> GetDisplayNameAsync(Guid userId, CancellationToken cancellationToken)
        => await database.Users
            .Where(user => user.Id == userId)
            .Select(user => user.DisplayName)
            .FirstOrDefaultAsync(cancellationToken) ?? "A teammate";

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
