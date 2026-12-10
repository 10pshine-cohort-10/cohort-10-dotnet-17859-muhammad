using Docket.Tests.Infrastructure;
using FluentAssertions;

namespace Docket.Tests.Tasks;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DashboardEndpointTests
{
    private readonly ApiFixture _fixture;

    public DashboardEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Summary_should_count_by_status_for_owner()
    {
        var client = await _fixture.NewUserClientAsync();
        await client.CreateTaskAsync(new { title = "Todo 1", status = "Todo" });
        await client.CreateTaskAsync(new { title = "Todo 2", status = "Todo" });
        await client.CreateTaskAsync(new { title = "Active", status = "InProgress" });
        await client.CreateTaskAsync(new { title = "Finished", status = "Done" });

        var summary = await client.GetSummaryAsync();

        summary.Todo.Should().Be(2);
        summary.InProgress.Should().Be(1);
        summary.Done.Should().Be(1);
        summary.Total.Should().Be(4);

        var other = await _fixture.NewUserClientAsync();
        var scoped = await other.GetSummaryAsync();
        scoped.Total.Should().Be(0);
    }

    [Fact]
    public async Task Summary_should_count_all_for_admin()
    {
        var admin = await _fixture.LoginAdminAsync();
        var baseline = await admin.GetSummaryAsync();

        var first = await _fixture.NewUserClientAsync();
        await first.CreateTaskAsync(new { title = "Admin view 1", status = "Todo" });

        var second = await _fixture.NewUserClientAsync();
        await second.CreateTaskAsync(new { title = "Admin view 2", status = "InProgress" });
        await second.CreateTaskAsync(new { title = "Admin view 3", status = "InProgress" });

        var after = await admin.GetSummaryAsync();

        after.Todo.Should().Be(baseline.Todo + 1);
        after.InProgress.Should().Be(baseline.InProgress + 2);
        after.Total.Should().Be(baseline.Total + 3);
    }
}
