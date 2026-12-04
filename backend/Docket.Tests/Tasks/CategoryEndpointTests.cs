using System.Net;
using System.Net.Http.Json;
using Docket.Tests.Infrastructure;
using FluentAssertions;

namespace Docket.Tests.Tasks;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class CategoryEndpointTests
{
    private readonly ApiFixture _fixture;

    public CategoryEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Create_category_should_return_created()
    {
        var client = await _fixture.NewUserClientAsync();
        var name = $"Focus {Guid.NewGuid():N}";

        var created = await client.CreateCategoryAsync(name);

        created.Name.Should().Be(name);
        created.TaskCount.Should().Be(0);
    }

    [Fact]
    public async Task Duplicate_category_should_conflict()
    {
        var client = await _fixture.NewUserClientAsync();
        var name = $"Dup {Guid.NewGuid():N}";
        await client.CreateCategoryAsync(name);

        var response = await client.PostAsJsonAsync("/api/v1/categories", new { name });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("duplicate_category");
    }

    [Fact]
    public async Task Rename_category_should_apply()
    {
        var client = await _fixture.NewUserClientAsync();
        var created = await client.CreateCategoryAsync($"Old {Guid.NewGuid():N}");

        var response = await client.PutAsJsonAsync($"/api/v1/categories/{created.Id}", new { name = "Renamed" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var renamed = await response.Content.ReadFromJsonAsync<CategoryPayload>();
        renamed.Should().NotBeNull();
        renamed!.Name.Should().Be("Renamed");
    }

    [Fact]
    public async Task Delete_category_in_use_should_conflict()
    {
        var client = await _fixture.NewUserClientAsync();
        var category = await client.CreateCategoryAsync($"Used {Guid.NewGuid():N}");
        await client.CreateTaskAsync(new { title = "Uses category", categoryId = category.Id });

        var response = await client.DeleteAsync($"/api/v1/categories/{category.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("category_in_use");
    }

    [Fact]
    public async Task Delete_unused_category_should_return_204()
    {
        var client = await _fixture.NewUserClientAsync();
        var category = await client.CreateCategoryAsync($"Spare {Guid.NewGuid():N}");

        var response = await client.DeleteAsync($"/api/v1/categories/{category.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var names = (await client.ListCategoriesAsync()).Select(c => c.Name);
        names.Should().NotContain(category.Name);
    }

    [Fact]
    public async Task List_should_scope_to_owner_and_show_all_to_admin()
    {
        var client = await _fixture.NewUserClientAsync();
        var ownerName = $"Owner {Guid.NewGuid():N}";
        await client.CreateCategoryAsync(ownerName);
        var other = await _fixture.NewUserClientAsync();

        var otherList = await other.ListCategoriesAsync();
        otherList.Should().NotContain(c => c.Name == ownerName);

        var admin = await _fixture.LoginAdminAsync();
        var adminList = await admin.ListCategoriesAsync();
        adminList.Should().Contain(c => c.Name == ownerName);
    }
}
