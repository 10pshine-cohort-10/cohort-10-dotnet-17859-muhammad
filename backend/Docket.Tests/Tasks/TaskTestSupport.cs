using System.Net;
using System.Net.Http.Json;
using Docket.Infrastructure.Identity;
using Docket.Tests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Docket.Tests.Tasks;

public static class TaskTestSupport
{
    public static async Task<HttpClient> LoginAdminAsync(this ApiFixture fixture)
    {
        var services = fixture.Factory.Services;
        const string email = "admin@docket.test";
        const string password = "Str0ng!Passw0rd";

        using (var scope = services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    Email = email,
                    UserName = email,
                    DisplayName = "Docket Admin"
                };

                var created = await users.CreateAsync(user, password);
                created.Succeeded.Should().BeTrue(
                    string.Join("; ", created.Errors.Select(error => error.Description)));
            }

            if (!await users.IsInRoleAsync(user, Docket.Application.Auth.Roles.Admin))
            {
                var assigned = await users.AddToRoleAsync(user, Docket.Application.Auth.Roles.Admin);
                assigned.Succeeded.Should().BeTrue(
                    string.Join("; ", assigned.Errors.Select(error => error.Description)));
            }
        }

        var client = ApiTestClient.CreateClient(fixture.Factory);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await login.Content.ReadFromJsonAsync<ApiTestClient.AuthPayload>();
        payload.Should().NotBeNull();
        payload!.User.Should().NotBeNull();
        return client.WithBearer(payload.AccessToken);
    }

    public static async Task<AuthenticatedClient> NewUserClientAsync(this ApiFixture fixture)
    {
        var client = ApiTestClient.CreateClient(fixture.Factory);
        var payload = await client.RegisterAsync();
        return new AuthenticatedClient(client.WithBearer(payload.AccessToken), payload.User);
    }

    public static async Task<TaskPayload> CreateTaskAsync(this HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/v1/tasks", body);
        response.StatusCode.Should().Be(
            HttpStatusCode.Created,
            await response.Content.ReadAsStringAsync());
        var payload = await response.Content.ReadFromJsonAsync<TaskPayload>();
        payload.Should().NotBeNull();
        return payload!;
    }

    public static async Task<TaskPayload> UpdateTaskAsync(
        this HttpClient client,
        Guid id,
        object body)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/tasks/{id}", body);
        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            await response.Content.ReadAsStringAsync());
        var payload = await response.Content.ReadFromJsonAsync<TaskPayload>();
        payload.Should().NotBeNull();
        return payload!;
    }

    public static async Task<PagedTasks> ListTasksAsync(this HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/tasks{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<PagedTasks>();
        payload.Should().NotBeNull();
        return payload!;
    }

    public static async Task<CategoryPayload> CreateCategoryAsync(this HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/categories", new { name });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var payload = await response.Content.ReadFromJsonAsync<CategoryPayload>();
        payload.Should().NotBeNull();
        return payload!;
    }

    public static async Task<IReadOnlyList<CategoryPayload>> ListCategoriesAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/categories");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<IReadOnlyList<CategoryPayload>>())!;
    }

    public static async Task<DashboardSummary> GetSummaryAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/dashboard/summary");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await response.Content.ReadFromJsonAsync<DashboardSummary>();
        summary.Should().NotBeNull();
        return summary!;
    }
}


public sealed record TaskPayload(
    Guid Id,
    string Title,
    string? Description,
    string Status,
    string Priority,
    Guid? CategoryId,
    string? CategoryName,
    Guid? AssigneeId,
    string? AssigneeEmail,
    string? AssigneeName,
    DateTimeOffset? DueDateUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string RowVersion);

public sealed record PagedTasks(
    IReadOnlyList<TaskPayload> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CategoryPayload(Guid Id, string Name, int TaskCount);

public sealed record DashboardSummary(int Todo, int InProgress, int Done, int Total);

public sealed class AuthenticatedClient
{
    public AuthenticatedClient(HttpClient client, ApiTestClient.UserPayload user)
    {
        Client = client;
        User = user;
    }

    public HttpClient Client { get; }

    public ApiTestClient.UserPayload User { get; }

    public Guid CurrentUserId => User.Id;

    public string CurrentUserEmail => User.Email;

    public Task<HttpResponseMessage> GetAsync(string requestUri) => Client.GetAsync(requestUri);

    public Task<HttpResponseMessage> PostAsJsonAsync(string requestUri, object body)
        => Client.PostAsJsonAsync(requestUri, body);

    public Task<HttpResponseMessage> PutAsJsonAsync(string requestUri, object body)
        => Client.PutAsJsonAsync(requestUri, body);

    public Task<HttpResponseMessage> DeleteAsync(string requestUri) => Client.DeleteAsync(requestUri);

    public Task<TaskPayload> CreateTaskAsync(object body) => TaskTestSupport.CreateTaskAsync(Client, body);

    public Task<TaskPayload> UpdateTaskAsync(Guid id, object body)
        => TaskTestSupport.UpdateTaskAsync(Client, id, body);

    public Task<PagedTasks> ListTasksAsync(string query) => TaskTestSupport.ListTasksAsync(Client, query);

    public Task<CategoryPayload> CreateCategoryAsync(string name)
        => TaskTestSupport.CreateCategoryAsync(Client, name);

    public Task<IReadOnlyList<CategoryPayload>> ListCategoriesAsync()
        => TaskTestSupport.ListCategoriesAsync(Client);

    public Task<DashboardSummary> GetSummaryAsync() => TaskTestSupport.GetSummaryAsync(Client);
}
