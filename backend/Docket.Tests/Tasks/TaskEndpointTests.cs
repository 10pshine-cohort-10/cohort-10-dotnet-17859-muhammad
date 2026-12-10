using System.Net;
using System.Net.Http.Json;
using Docket.Tests.Infrastructure;
using FluentAssertions;

namespace Docket.Tests.Tasks;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TaskEndpointTests
{
    private readonly ApiFixture _fixture;

    public TaskEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Create_should_return_created_task_for_owner()
    {
        var client = await _fixture.NewUserClientAsync();
        var due = DateTimeOffset.UtcNow.AddDays(3);

        var created = await client.CreateTaskAsync(new
        {
            title = "Write the report",
            description = "Include the numbers",
            status = "Todo",
            priority = "High",
            dueDateUtc = due
        });

        created.Title.Should().Be("Write the report");
        created.Description.Should().Be("Include the numbers");
        created.Status.Should().Be("Todo");
        created.Priority.Should().Be("High");
        created.AssigneeId.Should().BeNull();
        created.CategoryName.Should().BeNull();
        created.RowVersion.Should().NotBeEmpty();
        created.DueDateUtc.Should().BeCloseTo(due, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Create_should_reject_assigning_another_user()
    {
        var client = await _fixture.NewUserClientAsync();
        var other = await _fixture.NewUserClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/tasks", new
        {
            title = "Delegated",
            assigneeId = other.CurrentUserId
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("invalid_assignee");
    }

    [Fact]
    public async Task Create_should_reject_unknown_category()
    {
        var client = await _fixture.NewUserClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/tasks", new
        {
            title = "Categorised",
            categoryId = Guid.NewGuid()
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("invalid_category");
    }

    [Fact]
    public async Task Get_should_hide_other_users_tasks()
    {
        var client = await _fixture.NewUserClientAsync();
        var other = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Secret plan" });

        var response = await other.GetAsync($"/api/v1/tasks/{task.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_should_see_any_task()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Oversight target" });
        var admin = await _fixture.LoginAdminAsync();

        var response = await admin.GetAsync($"/api/v1/tasks/{task.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<TaskPayload>();
        payload!.Title.Should().Be("Oversight target");
    }

    [Fact]
    public async Task Admin_should_assign_any_user()
    {
        var member = await _fixture.NewUserClientAsync();
        var admin = await _fixture.LoginAdminAsync();

        var created = await admin.CreateTaskAsync(new
        {
            title = "Assigned work",
            assigneeId = member.CurrentUserId
        });

        created.AssigneeId.Should().Be(member.CurrentUserId);
        created.AssigneeEmail.Should().Be(member.CurrentUserEmail);
    }

    [Fact]
    public async Task Update_should_apply_changes_and_complete()
    {
        var client = await _fixture.NewUserClientAsync();
        var created = await client.CreateTaskAsync(new { title = "Draft", status = "Todo" });

        var updated = await client.UpdateTaskAsync(created.Id, new
        {
            title = "Published",
            description = "Shipped",
            status = "Done",
            priority = "Low",
            categoryId = (Guid?)null,
            assigneeId = (Guid?)null,
            dueDateUtc = (DateTimeOffset?)null,
            rowVersion = created.RowVersion
        });

        updated.Title.Should().Be("Published");
        updated.Status.Should().Be("Done");
        updated.CompletedAtUtc.Should().NotBeNull();
        updated.RowVersion.Should().NotBe(created.RowVersion);
    }

    [Fact]
    public async Task Update_with_stale_row_version_should_conflict()
    {
        var client = await _fixture.NewUserClientAsync();
        var created = await client.CreateTaskAsync(new { title = "Stale", status = "Todo" });

        var first = await client.PutAsJsonAsync($"/api/v1/tasks/{created.Id}", new
        {
            title = "First edit",
            status = "Todo",
            priority = "Medium",
            rowVersion = created.RowVersion
        });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var stale = await client.PutAsJsonAsync($"/api/v1/tasks/{created.Id}", new
        {
            title = "Second edit",
            status = "Todo",
            priority = "Medium",
            rowVersion = created.RowVersion
        });

        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiTestClient.ReadProblemCodeAsync(stale)).Should().Be("concurrency_conflict");
    }

    [Fact]
    public async Task Update_should_reject_assigning_another_user()
    {
        var client = await _fixture.NewUserClientAsync();
        var other = await _fixture.NewUserClientAsync();
        var created = await client.CreateTaskAsync(new { title = "Mine", status = "Todo" });

        var response = await client.PutAsJsonAsync($"/api/v1/tasks/{created.Id}", new
        {
            title = "Mine",
            status = "Todo",
            priority = "Medium",
            assigneeId = other.CurrentUserId,
            rowVersion = created.RowVersion
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("invalid_assignee");
    }

    [Fact]
    public async Task Update_other_users_task_should_return_404()
    {
        var client = await _fixture.NewUserClientAsync();
        var task = await client.CreateTaskAsync(new { title = "Not yours" });
        var other = await _fixture.NewUserClientAsync();

        var response = await other.PutAsJsonAsync($"/api/v1/tasks/{task.Id}", new
        {
            title = "Hijacked",
            status = "Todo",
            priority = "Medium",
            rowVersion = task.RowVersion
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_should_soft_delete_and_hide_from_list()
    {
        var client = await _fixture.NewUserClientAsync();
        var title = $"Delete me {Guid.NewGuid():N}";
        var created = await client.CreateTaskAsync(new { title, status = "Todo" });

        var delete = await client.DeleteAsync($"/api/v1/tasks/{created.Id}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var get = await client.GetAsync($"/api/v1/tasks/{created.Id}");
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var list = await client.ListTasksAsync($"?search={Uri.EscapeDataString(title)}");
        list.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task List_should_filter_by_status_and_priority()
    {
        var client = await _fixture.NewUserClientAsync();
        await client.CreateTaskAsync(new { title = "One", status = "Todo", priority = "High" });
        await client.CreateTaskAsync(new { title = "Two", status = "Todo", priority = "High" });
        await client.CreateTaskAsync(new { title = "Three", status = "Done", priority = "Low" });

        var filtered = await client.ListTasksAsync("?status=Todo&priority=High");

        filtered.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task List_should_paginate()
    {
        var client = await _fixture.NewUserClientAsync();
        for (var index = 1; index <= 3; index++)
        {
            await client.CreateTaskAsync(new { title = $"Paged {index}", status = "Todo" });
        }

        var page1 = await client.ListTasksAsync("?status=Todo&page=1&pageSize=2");
        var page2 = await client.ListTasksAsync("?status=Todo&page=2&pageSize=2");

        page1.TotalCount.Should().Be(3);
        page1.Items.Should().HaveCount(2);
        page2.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task List_should_search_titles()
    {
        var client = await _fixture.NewUserClientAsync();
        var token = Guid.NewGuid().ToString("N");
        await client.CreateTaskAsync(new { title = $"alpha {token}", status = "Todo" });
        await client.CreateTaskAsync(new { title = $"beta {token}", status = "Todo" });

        var both = await client.ListTasksAsync($"?search={Uri.EscapeDataString(token)}");
        var one = await client.ListTasksAsync($"?search={Uri.EscapeDataString("alpha")}");

        both.TotalCount.Should().Be(2);
        one.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task List_should_sort_by_due_date()
    {
        var client = await _fixture.NewUserClientAsync();
        await client.CreateTaskAsync(new { title = "Later", dueDateUtc = DateTimeOffset.UtcNow.AddDays(3) });
        await client.CreateTaskAsync(new { title = "Soonest", dueDateUtc = DateTimeOffset.UtcNow.AddDays(1) });
        await client.CreateTaskAsync(new { title = "Middle", dueDateUtc = DateTimeOffset.UtcNow.AddDays(2) });

        var list = await client.ListTasksAsync("?sortBy=dueDate&sortDir=asc");

        list.Items[0].Title.Should().Be("Soonest");
        list.Items[2].Title.Should().Be("Later");
    }

    [Fact]
    public async Task List_should_not_leak_other_users_tasks()
    {
        var client = await _fixture.NewUserClientAsync();
        await client.CreateTaskAsync(new { title = "Owners only", status = "Todo" });
        var other = await _fixture.NewUserClientAsync();

        var list = await other.ListTasksAsync("?status=Todo");

        list.TotalCount.Should().Be(0);
    }
}
