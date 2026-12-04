using Docket.Application.Tasks;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Docket.Api.Controllers;

[ApiController]
[Route("api/v1/categories")]
[Authorize]
public sealed class CategoriesController(
    ICategoryService categoryService,
    IValidator<UpsertCategoryRequest> validator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> List(
        CancellationToken cancellationToken)
        => Ok(await categoryService.ListAsync(cancellationToken));

    [HttpPost]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Create(
        UpsertCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(ToValidationProblem(validation));
        }

        var result = await categoryService.CreateAsync(request, cancellationToken);
        return result.Status switch
        {
            CategoryMutationStatus.Updated => StatusCode(
                StatusCodes.Status201Created,
                result.Category),
            CategoryMutationStatus.Duplicate => ToErrorResult(
                409,
                "duplicate_category",
                "A category with that name already exists."),
            _ => NotFoundProblem()
        };
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Rename(
        Guid id,
        UpsertCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return ValidationProblem(ToValidationProblem(validation));
        }

        var result = await categoryService.RenameAsync(id, request, cancellationToken);
        return result.Status switch
        {
            CategoryMutationStatus.Updated => Ok(result.Category!),
            CategoryMutationStatus.Duplicate => ToErrorResult(
                409,
                "duplicate_category",
                "A category with that name already exists."),
            _ => NotFoundProblem()
        };
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await categoryService.DeleteAsync(id, cancellationToken);
        return result.Status switch
        {
            CategoryMutationStatus.Deleted => NoContent(),
            CategoryMutationStatus.InUse => ToErrorResult(
                409,
                "category_in_use",
                "Move the tasks in this category to another one first."),
            _ => NotFoundProblem()
        };
    }

    private ObjectResult NotFoundProblem()
        => ToErrorResult(404, "not_found", "The category could not be found.");

    private static ValidationProblemDetails ToValidationProblem(ValidationResult validation)
    {
        var errors = validation.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).ToArray());

        return new ValidationProblemDetails(errors);
    }

    private static ObjectResult ToErrorResult(int statusCode, string code, string message)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
            Type = $"https://httpstatuses.com/{statusCode}"
        };
        problem.Extensions["code"] = code;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
