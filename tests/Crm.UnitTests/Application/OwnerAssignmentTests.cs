using Crm.Application.Common.Ownership;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using NSubstitute;

namespace Crm.UnitTests.Application;

// NSubstitute: arayüzlerin sahte (mock) örneklerini üretir. Veritabanı, HTTP, JWT yok: sadece kuralın kendisi test edilir.
// "Returns" = bu çağrı şunu döndürsün; "Received" = bu çağrı yapıldı mı?
public class OwnerAssignmentTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAccessScopeProvider _scopes = Substitute.For<IAccessScopeProvider>();
    private readonly IUserDirectory _users = Substitute.For<IUserDirectory>();
    private OwnerAssignment Sut => new(_currentUser, _scopes, _users);     // SUT: System Under Test

    [Fact]
    public async Task SalesRep_CannotAssign_EvenIfTargetExists()
    {
        _currentUser.Role.Returns(Roles.SalesRep);
        _users.ExistsAsync(5, Arg.Any<CancellationToken>()).Returns(true);

        var error = await Sut.CheckNewOwnerAsync(5, CancellationToken.None);

        Assert.Equal(ErrorType.Forbidden, error?.Type);
        await _users.DidNotReceive().ExistsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());   // Erken çıktı
    }

    [Fact]
    public async Task Manager_CanAssignToTeamMember()
    {
        _currentUser.Role.Returns(Roles.SalesManager);
        _users.ExistsAsync(5, Arg.Any<CancellationToken>()).Returns(true);
        _scopes.GetAsync(Arg.Any<CancellationToken>()).Returns(new AccessScope(false, [2, 5, 6]));

        Assert.Null(await Sut.CheckNewOwnerAsync(5, CancellationToken.None));
    }

    [Fact]
    public async Task Manager_CannotAssignOutsideTeam()
    {
        _currentUser.Role.Returns(Roles.SalesManager);
        _users.ExistsAsync(9, Arg.Any<CancellationToken>()).Returns(true);
        _scopes.GetAsync(Arg.Any<CancellationToken>()).Returns(new AccessScope(false, [2, 5, 6]));

        var error = await Sut.CheckNewOwnerAsync(9, CancellationToken.None);

        Assert.Equal(ErrorType.BusinessRule, error?.Type);
    }

    [Fact]
    public async Task UnknownUser_IsRejected()
    {
        _currentUser.Role.Returns(Roles.Admin);
        _users.ExistsAsync(42, Arg.Any<CancellationToken>()).Returns(false);

        var error = await Sut.CheckNewOwnerAsync(42, CancellationToken.None);

        Assert.Equal(ErrorType.BusinessRule, error?.Type);
        await _scopes.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Admin_CanAssignToAnyone()
    {
        _currentUser.Role.Returns(Roles.Admin);
        _users.ExistsAsync(42, Arg.Any<CancellationToken>()).Returns(true);
        _scopes.GetAsync(Arg.Any<CancellationToken>()).Returns(AccessScope.Everything);

        Assert.Null(await Sut.CheckNewOwnerAsync(42, CancellationToken.None));
    }
}
