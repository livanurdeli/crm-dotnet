using System.Net;
using System.Net.Http.Json;
using Crm.IntegrationTests.Infrastructure;

namespace Crm.IntegrationTests.Tests;

// Yetki: "temsilci başkasının verisine erişemiyor mu?" Gerçek HTTP isteği, gerçek JWT, gerçek policy'ler.
[Collection(ApiCollection.Name)]
public class AuthorizationTests(CrmApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await Factory.CreateClient().GetAsync("/api/companies");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithInvalidToken_Returns401()
    {
        var response = await Factory.ClientFor("bozuk.token.degeri").GetAsync("/api/companies");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Rep_CannotReadAnotherRepsCompany()
    {
        var rep1 = await As(Users.Rep1);
        var rep2 = await As(Users.Rep2);
        var companyId = await CreateCompany(rep1);

        Assert.Equal(HttpStatusCode.OK, (await rep1.GetAsync($"/api/companies/{companyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep2.GetAsync($"/api/companies/{companyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep2.PutAsJsonAsync($"/api/companies/{companyId}", new { name = "Ele geçirildi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep2.DeleteAsync($"/api/companies/{companyId}")).StatusCode);
    }

    [Fact]
    public async Task Rep_ListContainsOnlyOwnCompanies()
    {
        var rep1 = await As(Users.Rep1);
        var rep2 = await As(Users.Rep2);
        var rep1Company = await CreateCompany(rep1);
        await CreateCompany(rep2);

        var list = await ReadJson(await rep2.GetAsync("/api/companies?pageSize=100"));

        var ownerIds = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("ownerId").GetInt32()).Distinct().ToList();
        Assert.Equal([Users.Rep2.Id], ownerIds);
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetInt32() == rep1Company);
    }

    [Fact]
    public async Task Manager_CanReadTeamMembersCompany_ButNotOutsideTeam()
    {
        var manager = await As(Users.Manager);
        var teamCompany = await CreateCompany(await As(Users.Rep1));      // Rep1 müdürün ekibinde
        var otherCompany = await CreateCompany(await As(Users.Rep2));     // Rep2 değil

        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/companies/{teamCompany}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync($"/api/companies/{otherCompany}")).StatusCode);
    }

    [Fact]
    public async Task Rep_CannotChangeOwner_ManagerCanWithinTeam()
    {
        var rep1 = await As(Users.Rep1);
        var companyId = await CreateCompany(rep1);

        var byRep = await rep1.PutAsJsonAsync($"/api/companies/{companyId}/owner", new { ownerId = Users.Rep2.Id });
        Assert.Equal(HttpStatusCode.Forbidden, byRep.StatusCode);

        var manager = await As(Users.Manager);
        var outsideTeam = await manager.PutAsJsonAsync($"/api/companies/{companyId}/owner", new { ownerId = Users.Rep2.Id });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outsideTeam.StatusCode);
        var toSelf = await manager.PutAsJsonAsync($"/api/companies/{companyId}/owner", new { ownerId = Users.Manager.Id });
        Assert.True(toSelf.IsSuccessStatusCode, $"Beklenen 2xx, gelen {(int)toSelf.StatusCode}");
    }

    [Fact]
    public async Task AdminOnlyEndpoints_Return403ForOthers()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await (await As(Users.Rep1)).GetAsync("/api/trash")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await As(Users.Manager)).GetAsync("/api/trash")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await As(Users.Admin)).GetAsync("/api/trash")).StatusCode);
    }

    [Fact]
    public async Task OtherUsersImportJob_IsNotFound()
    {
        var response = await (await As(Users.Rep2)).GetAsync("/api/imports/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
