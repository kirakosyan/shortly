using System.Net;
using System.Net.Http.Json;
using Shortly.Api.Contracts;

namespace Shortly.Api.Tests;

[Collection(SmokeTestCollection.Name)]
public sealed class DomainManagementSmokeTests(SmokeTestFixture fixture)
{
    [Fact]
    public async Task DomainCrud_Flow_Works()
    {
        using var createResponse = await fixture.Client.PostAsJsonAsync(
            "/api/domains",
            new CreateDomainRequest("portal.test"));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<DomainResponse>();
        Assert.NotNull(created);
        Assert.Equal("portal.test", created.Domain);

        var domainsAfterCreate = await fixture.Client.GetFromJsonAsync<IReadOnlyList<DomainResponse>>("/api/domains");
        Assert.NotNull(domainsAfterCreate);
        Assert.Contains(domainsAfterCreate, domain => domain.Domain == "portal.test");

        using var updateResponse = await fixture.Client.PutAsJsonAsync(
            $"/api/domains/{created.Id}",
            new UpdateDomainRequest("portal-edited.test"));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var domainsAfterUpdate = await fixture.Client.GetFromJsonAsync<IReadOnlyList<DomainResponse>>("/api/domains");
        Assert.NotNull(domainsAfterUpdate);
        Assert.Contains(domainsAfterUpdate, domain => domain.Domain == "portal-edited.test");
        Assert.DoesNotContain(domainsAfterUpdate, domain => domain.Domain == "portal.test");

        using var deleteResponse = await fixture.Client.DeleteAsync($"/api/domains/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var domainsAfterDelete = await fixture.Client.GetFromJsonAsync<IReadOnlyList<DomainResponse>>("/api/domains");
        Assert.NotNull(domainsAfterDelete);
        Assert.DoesNotContain(domainsAfterDelete, domain => domain.Domain == "portal-edited.test");
    }

    [Fact]
    public async Task DomainCreate_Rejects_InvalidInput()
    {
        using var response = await fixture.Client.PostAsJsonAsync(
            "/api/domains",
            new CreateDomainRequest("https://not-allowed.test"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
