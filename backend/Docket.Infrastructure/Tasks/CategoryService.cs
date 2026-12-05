using Docket.Application.Common;
using Docket.Application.Tasks;
using Docket.Domain.Tasks;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Tasks;

public sealed class CategoryService(
    DocketDbContext database,
    ICurrentUserService currentUser,
    TimeProvider clock) : ICategoryService
{
    private bool IsAdmin => currentUser.IsAdmin;

    private Guid? UserId => currentUser.UserId;

    public async Task<IReadOnlyList<CategoryResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        IQueryable<TaskCategory> categories = database.Categories.AsNoTracking();

        if (!IsAdmin)
        {
            categories = categories.Where(category => category.OwnerId == userId);
        }

        var list = await categories
            .OrderBy(category => category.Name)
            .ToListAsync(cancellationToken);

        var counts = await database.Tasks
            .Where(task => task.CategoryId != null)
            .GroupBy(task => task.CategoryId!.Value)
            .Select(group => new { CategoryId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.CategoryId, item => item.Count, cancellationToken);

        return list
            .Select(category => new CategoryResponse(
                category.Id,
                category.Name,
                counts.GetValueOrDefault(category.Id)))
            .ToList();
    }

    public async Task<CategoryMutationResult> CreateAsync(
        UpsertCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var name = request.Name.Trim();

        if (await database.Categories.AnyAsync(
                category => category.OwnerId == userId && category.Name == name,
                cancellationToken))
        {
            return CategoryMutationResult.Duplicate();
        }

        var category = new TaskCategory
        {
            Id = Guid.NewGuid(),
            OwnerId = userId,
            Name = name,
            CreatedAtUtc = clock.GetUtcNow()
        };

        database.Categories.Add(category);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two concurrent creates can pass the check and race the unique index.
            // The losing insert becomes a clean 409 instead of a server error.
            return CategoryMutationResult.Duplicate();
        }

        return CategoryMutationResult.Updated(new CategoryResponse(category.Id, name, 0));
    }

    public async Task<CategoryMutationResult> RenameAsync(
        Guid id,
        UpsertCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var category = await database.Categories.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (category is null)
        {
            return CategoryMutationResult.NotFound();
        }

        var name = request.Name.Trim();
        if (await database.Categories.AnyAsync(
                item => item.Id != id && item.OwnerId == category.OwnerId && item.Name == name,
                cancellationToken))
        {
            return CategoryMutationResult.Duplicate();
        }

        category.Name = name;
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return CategoryMutationResult.Duplicate();
        }

        var count = await database.Tasks.CountAsync(
            task => task.CategoryId == id,
            cancellationToken);

        return CategoryMutationResult.Updated(new CategoryResponse(category.Id, name, count));
    }

    public async Task<CategoryMutationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        var category = await database.Categories.FirstOrDefaultAsync(
            item => item.Id == id && (IsAdmin || item.OwnerId == userId),
            cancellationToken);

        if (category is null)
        {
            return CategoryMutationResult.NotFound();
        }

        if (await database.Tasks.AnyAsync(task => task.CategoryId == id, cancellationToken))
        {
            return CategoryMutationResult.InUse();
        }

        database.Categories.Remove(category);
        await database.SaveChangesAsync(cancellationToken);
        return CategoryMutationResult.Deleted();
    }

    private Guid RequireUserId()
        => UserId ?? throw new InvalidOperationException("The current user is not authenticated.");
}
