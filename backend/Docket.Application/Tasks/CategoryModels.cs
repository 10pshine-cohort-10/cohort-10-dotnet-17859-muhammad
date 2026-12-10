namespace Docket.Application.Tasks;

public sealed record CategoryResponse(Guid Id, string Name, int TaskCount);

public sealed record UpsertCategoryRequest(string Name);

public enum CategoryMutationStatus
{
    Updated,
    Deleted,
    NotFound,
    Duplicate,
    InUse
}

public sealed record CategoryMutationResult(CategoryMutationStatus Status, CategoryResponse? Category)
{
    public static CategoryMutationResult Updated(CategoryResponse category) => new(CategoryMutationStatus.Updated, category);

    public static CategoryMutationResult Deleted() => new(CategoryMutationStatus.Deleted, null);

    public static CategoryMutationResult NotFound() => new(CategoryMutationStatus.NotFound, null);

    public static CategoryMutationResult Duplicate() => new(CategoryMutationStatus.Duplicate, null);

    public static CategoryMutationResult InUse() => new(CategoryMutationStatus.InUse, null);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponse>> ListAsync(CancellationToken cancellationToken);

    Task<CategoryMutationResult> CreateAsync(UpsertCategoryRequest request, CancellationToken cancellationToken);

    Task<CategoryMutationResult> RenameAsync(Guid id, UpsertCategoryRequest request, CancellationToken cancellationToken);

    Task<CategoryMutationResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
