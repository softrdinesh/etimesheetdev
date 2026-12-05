using System.Net;
using System.Net.Http.Headers;
using ETimeSheet.Shared.Enums;
using ETimeSheet.Tests.Fixtures;
using ETimeSheet.Tests.Helpers;
using ETimeSheet.Tests.TestData;

namespace ETimeSheet.Tests.Integration;

/// <summary>
/// Proves that the JWT bearer configuration really validates what it claims to:
/// presence, signature, issuer and lifetime.
/// <para>
/// Every controller is <c>[AllowAnonymous]</c> while authentication is
/// switched off, so no API endpoint answers 401 today. These tests therefore
/// call <see cref="ETimeSheetApiFactory.AuthenticationProbePath"/>, a test-only
/// endpoint on the shared host, in front of the real pipeline, that does exactly what an <c>[Authorize]</c> endpoint does:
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
    private const string ProbePath = ETimeSheetApiFactory.AuthenticationProbePath;

    public AuthenticationTests(SqlServerFixture fixture)
        : base(fixture)
    {
    }

    /// <summary>A client on the shared host, presenting <paramref name="authorization"/> if given.</summary>
    private HttpClient ProbeClient(AuthenticationHeaderValue? authorization = null)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = authorization;
        return client;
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
