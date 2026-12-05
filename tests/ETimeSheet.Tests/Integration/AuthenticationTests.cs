using System.Net;
using System.Net.Http.Headers;
using ETimeSheet.Shared.Enums;
using ETimeSheet.Tests.Fixtures;
using ETimeSheet.Tests.Helpers;
using ETimeSheet.Tests.TestData;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ETimeSheet.Tests.Integration;

/// <summary>
/// Proves that the JWT bearer configuration really validates what it claims to:
/// presence, signature, issuer and lifetime.
/// <para>
/// Every controller is <c>[AllowAnonymous]</c> while authentication is
/// switched off, so no API endpoint answers 401 today. These tests therefore
/// call <see cref="ProbePath"/>, a test-only endpoint placed in front of the
/// real pipeline that does exactly what an <c>[Authorize]</c> endpoint does:
/// it authenticates the request with the application's own default scheme -
/// the production <c>AddJwtBearer</c> registration and its
/// <c>TokenValidationParameters</c>, untouched - and challenges (401) when that
/// fails. Nothing else about the host is changed.
/// </para>
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationTestCollection.Name)]
public class AuthenticationTests : IntegrationTestBase
{
    private const string ProbePath = "/__test/authentication-probe";

    public AuthenticationTests(SqlServerFixture fixture)
        : base(fixture)
    {
    }

    /// <summary>
    /// A client on a host identical to <see cref="IntegrationTestBase.Factory"/>'s
    /// plus the authentication probe. The host is disposed with the test.
    /// </summary>
    private HttpClient ProbeClient(AuthenticationHeaderValue? authorization = null)
    {
        var host = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddTransient<IStartupFilter, AuthenticationProbeStartupFilter>()));

        _hosts.Add(host);

        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = authorization;
        return client;
    }

    private readonly List<WebApplicationFactory<Program>> _hosts = new();

    public override async Task DisposeAsync()
    {
        foreach (var host in _hosts)
        {
            await host.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    /// <summary>
    /// Answers <see cref="ProbePath"/> before the application's own pipeline:
    /// 200 when the default authentication scheme accepts the request, the
    /// scheme's own challenge (401) when it does not.
    /// </summary>
    private sealed class AuthenticationProbeStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Map(ProbePath, probe => probe.Run(async context =>
            {
                var result = await context.AuthenticateAsync();

                if (!result.Succeeded)
                {
                    await context.ChallengeAsync();
                    return;
                }

                context.Response.StatusCode = StatusCodes.Status200OK;
            }));

            next(app);
        };
    }

    [Fact]
    public async Task WithoutAToken_TheEndpointIsUnauthorized()
    {
        var client = ProbeClient();

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithAValidToken_TheEndpointSucceeds()
    {
        var client = ProbeClient(TestTokenFactory.BearerHeader(
            TimeLogTestData.EmployeeUserId,
            (int)RoleType.Employee));

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task WithAMalformedToken_TheEndpointIsUnauthorized()
    {
        var client = ProbeClient(new AuthenticationHeaderValue("Bearer", "this-is-not-a-jwt"));

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithATokenSignedByTheWrongKey_TheEndpointIsUnauthorized()
    {
        var client = ProbeClient(new AuthenticationHeaderValue(
            "Bearer",
            TestTokenFactory.CreateTokenWithWrongKey(
                TimeLogTestData.EmployeeUserId,
                (int)RoleType.Employee)));

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithAnUnexpectedIssuer_TheEndpointIsUnauthorized()
    {
        var client = ProbeClient(new AuthenticationHeaderValue(
            "Bearer",
            TestTokenFactory.CreateTokenWithWrongIssuer(
                TimeLogTestData.EmployeeUserId,
                (int)RoleType.Employee)));

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithAnExpiredToken_TheEndpointIsUnauthorized()
    {
        var client = ProbeClient(new AuthenticationHeaderValue(
            "Bearer",
            TestTokenFactory.CreateExpiredToken(
                TimeLogTestData.EmployeeUserId,
                (int)RoleType.Employee)));

        var response = await client.GetAsync(ProbePath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
