using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Docket.Tests.Infrastructure;

namespace Docket.Tests.Tasks;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TaskExtrasEndpointTests
{
    private readonly ApiFixture _fixture;

    public TaskExtrasEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Comments_should_add_and_list()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Commented task", status = "Todo" });

        var add = await client.PostAsJsonAsync($"/api/v1/tasks/{task.Id}/comments", new
        {
            body = "First note"
        });
        add.StatusCode.Should().Be(HttpStatusCode.Created);
        var added = await add.Content.ReadFromJsonAsync<TaskCommentPayload>();
        added!.Body.Should().Be("First note");
        added.AuthorEmail.Should().Be(client.CurrentUserEmail);

        var second = await client.PostAsJsonAsync($"/api/v1/tasks/{task.Id}/comments", new
        {
            body = "Second note"
        });
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var list = await client.GetAsync($"/api/v1/tasks/{task.Id}/comments");
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        var comments = await list.Content.ReadFromJsonAsync<List<TaskCommentPayload>>();
        comments.Should().HaveCount(2);
        comments![0].Body.Should().Be("First note");
        comments[1].Body.Should().Be("Second note");
    }

    [Fact]
    public async Task Comments_should_reject_empty_body()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Empty comment task", status = "Todo" });

        var response = await client.PostAsJsonAsync($"/api/v1/tasks/{task.Id}/comments", new { body = "  " });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Comments_on_other_users_task_should_return_404()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Private task", status = "Todo" });
        var other = await _fixture.NewUserClientAsync();

        var response = await other.PostAsJsonAsync($"/api/v1/tasks/{task.Id}/comments", new { body = "Sneaky" });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Duplicate_should_copy_task_as_a_todo()
    {
        var client = await _fixture.NewUserClientAsync();
        var created = await client.CreateTaskAsync(new
        {
            title = "Original",
            description = "Details",
            status = "InProgress",
            priority = "High"
        });

        var response = await client.PostAsJsonAsync($"/api/v1/tasks/{created.Id}/duplicate", new { });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var copy = await response.Content.ReadFromJsonAsync<TaskPayload>();

        copy!.Id.Should().NotBe(created.Id);
        copy.Title.Should().Be("Original (copy)");
        copy.Status.Should().Be("Todo");
        copy.CompletedAtUtc.Should().BeNull();
        copy.Priority.Should().Be("High");
        copy.Description.Should().Be("Details");
    }

    [Fact]
    public async Task Duplicate_other_users_task_should_return_404()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Original", status = "Todo" });
        var other = await _fixture.NewUserClientAsync();

        var response = await other.PostAsJsonAsync($"/api/v1/tasks/{task.Id}/duplicate", new { });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Bulk_complete_should_finish_selected_tasks()
    {
        var client = await _fixture.NewUserClientAsync();
        var one = await client.CreateTaskAsync(new { title = "Bulk 1", status = "Todo" });
        var two = await client.CreateTaskAsync(new { title = "Bulk 2", status = "Todo" });
        var other = await client.CreateTaskAsync(new { title = "Bulk done already", status = "Done" });

        var response = await client.PostAsJsonAsync("/api/v1/tasks/bulk", new
        {
            ids = new[] { one.Id, two.Id, other.Id },
            action = "complete"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<BulkResultPayload>();
        result!.Updated.Should().Be(2);

        var after = await client.GetAsync($"/api/v1/tasks/{one.Id}");
        var payload = await after.Content.ReadFromJsonAsync<TaskPayload>();
        payload!.Status.Should().Be("Done");
    }

    [Fact]
    public async Task Bulk_delete_should_remove_selected_tasks()
    {
        var client = await _fixture.NewUserClientAsync();
        var one = await client.CreateTaskAsync(new { title = "Bulk del 1", status = "Todo" });
        var two = await client.CreateTaskAsync(new { title = "Bulk del 2", status = "Todo" });

        var response = await client.PostAsJsonAsync("/api/v1/tasks/bulk", new
        {
            ids = new[] { one.Id, two.Id },
            action = "delete"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<BulkResultPayload>();
        result!.Deleted.Should().Be(2);

        var list = await client.ListTasksAsync("?status=Todo");
        list.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Bulk_should_ignore_other_users_tasks()
    {
        var client = await _fixture.NewUserClientAsync();
        var theirs = await client.CreateTaskAsync(new { title = "Theirs", status = "Todo" });
        var other = await _fixture.NewUserClientAsync();

        var response = await other.PostAsJsonAsync("/api/v1/tasks/bulk", new
        {
            ids = new[] { theirs.Id },
            action = "delete"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<BulkResultPayload>();
        result!.Deleted.Should().Be(0);

        var stillThere = await client.GetAsync($"/api/v1/tasks/{theirs.Id}");
        stillThere.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

public sealed record TaskCommentPayload(
    Guid Id,
    Guid TaskId,
    string AuthorEmail,
    string? AuthorName,
    string Body,
    DateTimeOffset CreatedAtUtc);

public sealed record BulkResultPayload(int Updated, int Deleted);
