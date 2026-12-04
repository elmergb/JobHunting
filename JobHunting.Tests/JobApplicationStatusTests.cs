using JobHunting.Domain;
using JobHunting.Domain.DomainEvents;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Exceptions;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.ValueObjects;

namespace JobHunting.Tests;

public class JobApplicationStatusTests
{
    private static JobApplication Create() => JobApplication.Create(
        "test-user", CompanyId.New(), "Developer", null, ApplicationSource.LinkedIn(""));

    [Fact]
    public void CanSkipStraightToOfferWithoutOfferDetails()
    {
        var application = Create();
        var appliedDate = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        application.Apply(appliedDate);
        var before = DateTime.UtcNow;

        application.MoveToStatus(ApplicationStatus.Offer, "Direct offer");

        Assert.Equal(ApplicationStatus.Offer, application.Status);
        Assert.Null(application.Offer);
        Assert.Equal(appliedDate, application.AppliedDate);
        var change = application.History.Last();
        Assert.Equal(ApplicationStatus.Applied, change.FromStatus);
        Assert.Equal(ApplicationStatus.Offer, change.ToStatus);
        Assert.Equal("Direct offer", change.Reason);
        Assert.InRange(change.ChangedAt, before, DateTime.UtcNow);
        Assert.Contains(application.DomainEvents, item => item is StatusChangedEvent status && status.To == ApplicationStatus.Offer);
    }

    [Fact]
    public void CanReturnToPriorStageAndReopenTerminalStatus()
    {
        var application = Create();
        var appliedDate = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        application.Apply(appliedDate);

        application.MoveToStatus(ApplicationStatus.Interview);
        application.MoveToStatus(ApplicationStatus.Applied);
        application.MoveToStatus(ApplicationStatus.Closed, closureReason: ApplicationClosureReason.Rejected);
        application.MoveToStatus(ApplicationStatus.Interview);

        Assert.Equal(ApplicationStatus.Interview, application.Status);
        Assert.Equal(appliedDate, application.AppliedDate);
        Assert.Equal(5, application.History.Count);
        Assert.Equal(ApplicationStatus.Closed, application.History.Last().FromStatus);
        Assert.Equal(ApplicationClosureReason.Rejected, application.History.Last().FromClosureReason);
    }

    [Fact]
    public void InvalidOrUnchangedStatusDoesNotChangeHistory()
    {
        var application = Create();
        application.Apply(DateTime.UtcNow);
        var historyCount = application.History.Count;

        Assert.Throws<DomainException>(() => application.MoveToStatus((ApplicationStatus)99));
        Assert.Throws<DomainException>(() => application.MoveToStatus(ApplicationStatus.Applied));

        Assert.Equal(ApplicationStatus.Applied, application.Status);
        Assert.Equal(historyCount, application.History.Count);
    }

    [Fact]
    public void OfferDetailsCanBeAttachedAfterOfferStatus()
    {
        var application = Create();
        application.Apply(DateTime.UtcNow);
        application.MoveToStatus(ApplicationStatus.Offer);
        var historyCount = application.History.Count;
        var offer = Offer.Create(application.Id, new Money(100000));

        application.AddOffer(offer);

        Assert.Same(offer, application.Offer);
        Assert.Equal(ApplicationStatus.Offer, application.Status);
        Assert.Equal(historyCount, application.History.Count);
    }

    [Fact]
    public void ClosedOutcomeCanBeRevisedAndHistoryRetainsBothReasons()
    {
        var application = Create();
        application.Apply(DateTime.UtcNow);
        application.MoveToStatus(ApplicationStatus.Closed, closureReason: ApplicationClosureReason.Rejected);
        application.MoveToStatus(ApplicationStatus.Closed, closureReason: ApplicationClosureReason.Accepted);

        Assert.Equal(ApplicationStatus.Closed, application.Status);
        Assert.Equal(ApplicationClosureReason.Accepted, application.ClosureReason);
        Assert.Equal(ApplicationClosureReason.Rejected, application.History.Last().FromClosureReason);
        Assert.Equal(ApplicationClosureReason.Accepted, application.History.Last().ToClosureReason);
    }
}
