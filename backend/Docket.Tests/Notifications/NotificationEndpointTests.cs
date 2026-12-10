using System.Net;
using System.Net.Http.Json;
using Docket.Tests.Infrastructure;
using Docket.Tests.Tasks;
using FluentAssertions;

namespace Docket.Tests.Notifications;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class NotificationEndpointTests
{
    private readonly ApiFixture _fixture;

    public NotificationEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Assignment_creates_a_notification_for_the_assignee()
    {
        var admin = await _fixture.LoginAdminAsync();
        var assignee = await _fixture.NewUserClientAsync();

        var task = await admin.CreateTaskAsync(new
        {
            title = "Prepare the demo",
            assigneeId = assignee.CurrentUserId
        });

        var inbox = await ListAsync(assignee.Client);
        var notification = inbox.Items.Should()
            .ContainSingle(item => item.TaskId == task.Id)
            .Subject;

        notification.Type.Should().Be("task_assigned");
        notification.Title.Should().Contain("assigned you a task");
        notification.Body.Should().Be("Prepare the demo");
        notification.IsRead.Should().BeFalse();
        inbox.Unread.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task Reassignment_creates_a_notification_only_for_the_new_assignee()
    {
        var admin = await _fixture.LoginAdminAsync();
        var first = await _fixture.NewUserClientAsync();
        var second = await _fixture.NewUserClientAsync();

        var task = await admin.CreateTaskAsync(new
        {
            title = "Move the meeting",
            assigneeId = first.CurrentUserId
        });

        await admin.UpdateTaskAsync(task.Id, new
        {
            title = task.Title,
            status = "Todo",
            priority = "Medium",
            assigneeId = second.CurrentUserId,
            rowVersion = task.RowVersion
        });

        var firstInbox = await ListAsync(first.Client);
        firstInbox.Items.Should().ContainSingle(item => item.TaskId == task.Id);

        var secondInbox = await ListAsync(second.Client);
        secondInbox.Items.Should().ContainSingle(item => item.TaskId == task.Id);
    }

    [Fact]
    public async Task Summary_counts_unread_notifications()
    {
        var admin = await _fixture.LoginAdminAsync();
        var assignee = await _fixture.NewUserClientAsync();

        await admin.CreateTaskAsync(new { title = "One", assigneeId = assignee.CurrentUserId });
        await admin.CreateTaskAsync(new { title = "Two", assigneeId = assignee.CurrentUserId });

        var summary = await GetSummaryAsync(assignee.Client);

        summary.Unread.Should().Be(2);
    }

    [Fact]
    public async Task Marking_one_notification_read_lowers_the_unread_count()
    {
        var admin = await _fixture.LoginAdminAsync();
        var assignee = await _fixture.NewUserClientAsync();

        var task = await admin.CreateTaskAsync(new
        {
            title = "Read me",
            assigneeId = assignee.CurrentUserId
        });
        var inbox = await ListAsync(assignee.Client);
        var notification = inbox.Items.Single(item => item.TaskId == task.Id);

        var response = await assignee.PostAsJsonAsync(
            $"/api/v1/notifications/{notification.Id}/read",
            new { });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var summary = await GetSummaryAsync(assignee.Client);
        summary.Unread.Should().Be(0);
    }

    [Fact]
    public async Task Mark_all_read_clears_the_inbox()
    {
        var admin = await _fixture.LoginAdminAsync();
        var assignee = await _fixture.NewUserClientAsync();

        await admin.CreateTaskAsync(new { title = "A", assigneeId = assignee.CurrentUserId });
        await admin.CreateTaskAsync(new { title = "B", assigneeId = assignee.CurrentUserId });

        var response = await assignee.PostAsJsonAsync("/api/v1/notifications/read-all", new { });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var summary = await GetSummaryAsync(assignee.Client);
        summary.Unread.Should().Be(0);
    }

    [Fact]
    public async Task Users_only_see_and_read_their_own_notifications()
    {
        var admin = await _fixture.LoginAdminAsync();
        var assignee = await _fixture.NewUserClientAsync();
        var outsider = await _fixture.NewUserClientAsync();

        var task = await admin.CreateTaskAsync(new
        {
            title = "Private handoff",
            assigneeId = assignee.CurrentUserId
        });
        var inbox = await ListAsync(assignee.Client);
        var notification = inbox.Items.Single(item => item.TaskId == task.Id);

        var outsiderInbox = await ListAsync(outsider.Client);
        outsiderInbox.Items.Should().NotContain(item => item.Id == notification.Id);

        var response = await outsider.PostAsJsonAsync(
            $"/api/v1/notifications/{notification.Id}/read",
            new { });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task<NotificationInboxPayload> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/notifications");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var inbox = await response.Content.ReadFromJsonAsync<NotificationInboxPayload>();
        inbox.Should().NotBeNull();
        return inbox!;
    }

    private static async Task<NotificationSummaryPayload> GetSummaryAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/notifications/summary");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await response.Content.ReadFromJsonAsync<NotificationSummaryPayload>();
        summary.Should().NotBeNull();
        return summary!;
    }
}

public sealed record NotificationPayload(
    Guid Id,
    string Type,
    string Title,
    string? Body,
    Guid? TaskId,
    bool IsRead,
    DateTimeOffset CreatedAtUtc);

public sealed record NotificationInboxPayload(IReadOnlyList<NotificationPayload> Items, int Unread);

public sealed record NotificationSummaryPayload(int Unread);
