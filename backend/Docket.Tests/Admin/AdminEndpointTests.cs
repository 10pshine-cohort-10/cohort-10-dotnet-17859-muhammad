using System.Net;
using System.Net.Http.Json;
using Docket.Tests.Infrastructure;
using Docket.Tests.Tasks;
using FluentAssertions;

namespace Docket.Tests.Admin;

[Collection(ApiCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AdminEndpointTests
{
    private readonly ApiFixture _fixture;

    public AdminEndpointTests(ApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Non_admin_cannot_list_users()
    {
        var user = await _fixture.NewUserClientAsync();

        var response = await user.GetAsync("/api/v1/admin/users");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_can_list_users_with_roles()
    {
        var admin = await _fixture.LoginAdminAsync();
        var user = await _fixture.NewUserClientAsync();

        var users = await ListUsersAsync(admin);

        var listed = users.Single(item => item.Id == user.CurrentUserId);
        listed.Email.Should().Be(user.CurrentUserEmail);
        listed.Roles.Should().Contain("User");
        listed.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Admin_can_promote_and_demote_a_user()
    {
        var admin = await _fixture.LoginAdminAsync();
        var user = await _fixture.NewUserClientAsync();

        var promoted = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/role",
            new { role = "Admin" });
        promoted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterPromotion = await ListUsersAsync(admin);
        afterPromotion.Single(item => item.Id == user.CurrentUserId).Roles.Should().Contain("Admin");

        var demoted = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/role",
            new { role = "User" });
        demoted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterDemotion = await ListUsersAsync(admin);
        var listed = afterDemotion.Single(item => item.Id == user.CurrentUserId);
        listed.Roles.Should().Contain("User").And.NotContain("Admin");
    }

    [Fact]
    public async Task Admin_cannot_change_own_role()
    {
        var admin = await _fixture.LoginAdminAsync();
        var me = (await ListUsersAsync(admin)).Single(user => user.Email == "admin@docket.test");

        var response = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{me.Id}/role",
            new { role = "User" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("cannot_modify_self");
    }

    [Fact]
    public async Task Admin_cannot_use_an_unknown_role()
    {
        var admin = await _fixture.LoginAdminAsync();
        var user = await _fixture.NewUserClientAsync();

        var response = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/role",
            new { role = "Owner" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiTestClient.ReadProblemCodeAsync(response)).Should().Be("invalid_role");
    }

    [Fact]
    public async Task The_last_active_admin_cannot_be_demoted()
    {
        var admin = await _fixture.LoginAdminAsync();
        var other = await _fixture.NewUserClientAsync();

        var promote = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{other.CurrentUserId}/role",
            new { role = "Admin" });
        promote.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deactivate = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{other.CurrentUserId}/active",
            new { isActive = false });
        deactivate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var demote = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{other.CurrentUserId}/role",
            new { role = "User" });

        demote.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiTestClient.ReadProblemCodeAsync(demote)).Should().Be("last_admin");
    }

    [Fact]
    public async Task Deactivated_user_cannot_sign_in()
    {
        var admin = await _fixture.LoginAdminAsync();
        var user = await _fixture.NewUserClientAsync();

        var deactivate = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/active",
            new { isActive = false });
        deactivate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var client = ApiTestClient.CreateClient(_fixture.Factory);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = user.CurrentUserEmail,
            password = ApiTestClient.ValidPassword
        });

        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiTestClient.ReadProblemCodeAsync(login)).Should().Be("account_inactive");
    }

    [Fact]
    public async Task Deactivation_revokes_refresh_tokens()
    {
        var admin = await _fixture.LoginAdminAsync();
        var client = ApiTestClient.CreateClient(_fixture.Factory);
        var email = ApiTestClient.UniqueEmail();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            password = ApiTestClient.ValidPassword,
            displayName = "Revoked User"
        });
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        var payload = await register.Content.ReadFromJsonAsync<ApiTestClient.AuthPayload>();
        payload.Should().NotBeNull();
        var cookie = ApiTestClient.ReadRefreshCookie(register);
        cookie.Should().NotBeNull();

        var deactivate = await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{payload!.User.Id}/active",
            new { isActive = false });
        deactivate.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh")
            .WithCookie(cookie!);
        var refresh = await client.SendAsync(request);

        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ApiTestClient.ReadProblemCodeAsync(refresh)).Should().Be("invalid_refresh_token");
    }

    [Fact]
    public async Task Admin_changes_are_written_to_the_audit_log()
    {
        var admin = await _fixture.LoginAdminAsync();
        var user = await _fixture.NewUserClientAsync();

        await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/role",
            new { role = "Admin" });
        await admin.PutAsJsonAsync(
            $"/api/v1/admin/users/{user.CurrentUserId}/role",
            new { role = "User" });

        var response = await admin.GetAsync("/api/v1/admin/audit?take=200");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var entries = await response.Content.ReadFromJsonAsync<IReadOnlyList<AdminAuditPayload>>();
        entries.Should().NotBeNull();

        var forUser = entries!
            .Where(entry => entry.TargetUserId == user.CurrentUserId)
            .ToList();
        forUser.Should().Contain(entry => entry.Action == "user_promoted");
        forUser.Should().Contain(entry => entry.Action == "user_demoted");
        forUser.Should().OnlyContain(entry => entry.ActorEmail == "admin@docket.test");
    }

    private static async Task<IReadOnlyList<AdminUserPayload>> ListUsersAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/admin/users");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var users = await response.Content.ReadFromJsonAsync<IReadOnlyList<AdminUserPayload>>();
        users.Should().NotBeNull();
        return users!;
    }
}

public sealed record AdminUserPayload(
    Guid Id,
    string Email,
    string DisplayName,
    string[] Roles,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record AdminAuditPayload(
    Guid Id,
    Guid ActorId,
    string ActorEmail,
    string ActorName,
    string Action,
    Guid TargetUserId,
    string TargetEmail,
    string TargetName,
    DateTimeOffset CreatedAtUtc);
