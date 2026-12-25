using Badil.Domain.Common;
using Badil.Domain.Entities;
using Badil.Domain.Enums;

namespace Badil.Domain.Tests;

public class ListingRelationshipTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void MatchValidatesReferencesAndDistanceIndependently()
    {
        var id = Guid.NewGuid();
        var match = new Match(id, id, 0, Now);
        Assert.Equal(id, match.RequestId);
        Assert.Throws<DomainException>(() => new Match(Guid.Empty, id, 0, Now));
        Assert.Throws<DomainException>(() => new Match(id, Guid.Empty, 0, Now));
        Assert.Throws<DomainException>(() => new Match(id, id, -1, Now));
    }

    [Fact]
    public void ConversationRequiresOneListingAndMessagesFromParticipants()
    {
        var owner = Guid.NewGuid();
        var initiator = Guid.NewGuid();
        var listing = Guid.NewGuid();
        Assert.Throws<DomainException>(() => new Conversation(ListingType.Offer, listing, listing, initiator, owner, Now));
        Assert.Throws<DomainException>(() => new Conversation(ListingType.Offer, null, null, initiator, owner, Now));
        Assert.Throws<DomainException>(() => new Conversation(ListingType.Request, null, listing, owner, owner, Now));
        var chat = new Conversation(ListingType.Request, null, listing, initiator, owner, Now);
        Assert.Throws<DomainException>(() => chat.Send(Guid.NewGuid(), "Hello", Now));
        Assert.Equal(chat.Id, chat.Send(initiator, "Hello", Now).ConversationId);
        Assert.Equal(chat.Id, chat.Send(owner, "Reply", Now).ConversationId);
    }

    [Fact]
    public void OwnerAndInvitedAdminHaveDifferentCreationRules()
    {
        var owner = Guid.NewGuid();
        var invited = Guid.NewGuid();
        var seeded = new AdminProfile(owner, "Owner", true, true, null, Now);
        Assert.True(seeded.MustChangePassword);
        var admin = new AdminProfile(invited, "Admin", false, false, owner, Now);
        Assert.Equal(owner, admin.InvitedByUserId);
        Assert.Throws<DomainException>(() => new AdminProfile(owner, "Owner", true, true, invited, Now));
        Assert.Throws<DomainException>(() => new AdminProfile(invited, "Admin", false, false, null, Now));
    }

    [Fact]
    public void NotificationRequiresAnEventKeyAndAcceptsAnInternalRoute()
    {
        var deal = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        Notification Create(string key, string route) => new(recipient, NotificationType.DealAccepted,
            key, "Accepted", "Your deal was accepted", "Deal", deal, route, Now);
        var route = $"/deals/{deal}";
        var key = $"deal:{deal}:accepted";
        var notification = Create(key, route);
        Assert.Equal((key, route), (notification.EventKey, notification.DeepLink));
        Assert.Throws<DomainException>(() => Create(" ", route));
        Assert.Throws<DomainException>(() => Create(key, "//external.example"));
    }
}
