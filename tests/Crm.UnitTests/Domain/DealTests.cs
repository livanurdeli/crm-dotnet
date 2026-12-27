using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Crm.Domain.Events;

namespace Crm.UnitTests.Domain;

// AAA deseni: Arrange (hazırla) → Act (çalıştır) → Assert (doğrula). Her test TEK bir davranışı anlatır;
// adı "Metot_Durum_Beklenen" biçiminde: test kırıldığında ad, neyin bozulduğunu söyler.
public class DealTests
{
    private static readonly DateTime Now = new(2027, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private const int OwnerId = 7;

    private static Deal NewDeal() => Deal.Open(companyId: 1, contactId: null, "ERP projesi", 100_000m, "TRY", null, OwnerId, Now);

    [Fact]
    public void Open_StartsInNewStage_WithFirstHistoryRow()
    {
        var deal = NewDeal();

        Assert.Equal(DealStage.New, deal.Stage);
        var history = Assert.Single(deal.StageHistory);
        Assert.Null(history.FromStage);
        Assert.Equal(DealStage.New, history.ToStage);
    }

    [Fact]
    public void ChangeStage_ToSameStage_ReturnsError()
    {
        var deal = NewDeal();

        var error = deal.ChangeStage(DealStage.New, null, OwnerId, Now);

        Assert.NotNull(error);
        Assert.Single(deal.StageHistory);          // Hata durumunda entity değişmez
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChangeStage_ToLostWithoutReason_ReturnsError(string? reason)
    {
        var deal = NewDeal();

        var error = deal.ChangeStage(DealStage.Lost, reason, OwnerId, Now);

        Assert.NotNull(error);
        Assert.Equal(DealStage.New, deal.Stage);
    }

    [Fact]
    public void ChangeStage_ToLostWithReason_SetsReasonAndClosedAt()
    {
        var deal = NewDeal();

        var error = deal.ChangeStage(DealStage.Lost, "  Fiyat yüksek  ", OwnerId, Now);

        Assert.Null(error);
        Assert.Equal(DealStage.Lost, deal.Stage);
        Assert.Equal("Fiyat yüksek", deal.LostReason);
        Assert.Equal(Now, deal.ClosedAt);
    }

    [Fact]
    public void ChangeStage_ToWon_RaisesDealWonEvent()
    {
        var deal = NewDeal();

        deal.ChangeStage(DealStage.Won, null, OwnerId, Now);

        var e = Assert.IsType<DealWonEvent>(Assert.Single(deal.GetDomainEvents()));
        Assert.Equal(100_000m, e.Amount);
        Assert.Equal(OwnerId, e.OwnerId);
        Assert.Equal(Now, deal.ClosedAt);
    }

    [Theory]
    [InlineData(DealStage.New)]
    [InlineData(DealStage.Proposal)]
    [InlineData(DealStage.Lost)]
    public void ChangeStage_FromWon_IsNotAllowed(DealStage to)
    {
        var deal = NewDeal();
        deal.ChangeStage(DealStage.Won, null, OwnerId, Now);

        var error = deal.ChangeStage(to, "sebep", OwnerId, Now);

        Assert.NotNull(error);
        Assert.Equal(DealStage.Won, deal.Stage);
    }

    [Fact]
    public void ChangeStage_FromLostToWon_IsNotAllowed_ButReopenIs()
    {
        var deal = NewDeal();
        deal.ChangeStage(DealStage.Lost, "Rakip", OwnerId, Now);

        Assert.NotNull(deal.ChangeStage(DealStage.Won, null, OwnerId, Now));
        Assert.Null(deal.ChangeStage(DealStage.Negotiation, null, OwnerId, Now));
        Assert.Null(deal.ClosedAt);                 // Yeniden açılınca kapanış ve sebep temizlenir
        Assert.Null(deal.LostReason);
    }

    [Fact]
    public void ChangeStage_RecordsEveryTransitionInHistory()
    {
        var deal = NewDeal();

        deal.ChangeStage(DealStage.Meeting, null, OwnerId, Now);
        deal.ChangeStage(DealStage.Proposal, null, OwnerId, Now);
        deal.ChangeStage(DealStage.Won, null, OwnerId, Now);

        Assert.Equal(
            [(null, DealStage.New), (DealStage.New, DealStage.Meeting), (DealStage.Meeting, DealStage.Proposal), (DealStage.Proposal, DealStage.Won)],
            deal.StageHistory.Select(h => (h.FromStage, h.ToStage)).ToList());
    }

    [Fact]
    public void AssignTo_SameOwner_RaisesNothing()
    {
        var deal = NewDeal();

        deal.AssignTo(OwnerId, assignedById: 1, Now);

        Assert.Empty(deal.GetDomainEvents());
    }

    [Fact]
    public void AssignTo_NewOwner_RaisesAssignedEventWithPreviousOwner()
    {
        var deal = NewDeal();

        deal.AssignTo(9, assignedById: 1, Now);

        var e = Assert.IsType<DealAssignedEvent>(Assert.Single(deal.GetDomainEvents()));
        Assert.Equal((9, OwnerId, 1), (e.NewOwnerId, e.PreviousOwnerId, e.AssignedById));
        Assert.Equal(9, deal.OwnerId);
    }
}
