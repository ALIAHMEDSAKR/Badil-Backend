using Badil.Domain.Common;
using Badil.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;
using Badil.Domain.Entities;
using Badil.Domain.ValueObjects;


namespace Badil.Domain.Tests
{
    public class FactoryProfileTests
    {
        private static readonly DateTime Now =
    new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        private static FactoryProfile NewFactory() =>
            new(Guid.NewGuid(), "Mill", "Paper", "Street", "Cairo",
                new GeoLocation(30, 31), Now);

        private static FactoryProfile NewSubmittedFactory()
        {
            var factory = NewFactory();
            factory.UpdateVerificationDetails("register", "tax");
            factory.SubmitForVerification(Now);
            return factory;
        }



        [Fact]



        public void VerificationSubmissionRequiresDocumentsAndCannotBeRepeated()
        {
            var factory = NewFactory();

            Assert.Throws<DomainException>(() => factory.SubmitForVerification(Now));
            Assert.Throws<DomainException>(() => factory.Approve(Guid.NewGuid(), Now));
            Assert.Throws<DomainException>(() => factory.Reject(Guid.NewGuid(), "Reason", Now));
            Assert.Equal(VerificationStatus.NotSubmitted, factory.VerificationStatus);

            factory.UpdateVerificationDetails("register", "tax");
            factory.SubmitForVerification(Now);

            Assert.Throws<DomainException>(() => factory.SubmitForVerification(Now.AddMinutes(1)));
            Assert.Throws<DomainException>(() => factory.UpdateVerificationDetails("new-register", "new-tax"));
            Assert.Equal(VerificationStatus.Pending, factory.VerificationStatus);

            factory.Approve(Guid.NewGuid(), Now);
            Assert.Throws<DomainException>(() => factory.SubmitForVerification(Now.AddDays(1)));
        }

        [Fact]
        public void ApprovalRequiresValidReviewerAndReviewTime()
        {
            var factory = NewSubmittedFactory();
            var adminId = Guid.NewGuid();

            Assert.Throws<DomainException>(() => factory.Approve(Guid.Empty, Now));
            Assert.Throws<DomainException>(() => factory.Approve(adminId, Now.AddTicks(-1)));
            Assert.Throws<DomainException>(() => factory.Approve(
                adminId, DateTime.SpecifyKind(Now, DateTimeKind.Unspecified)));

            Assert.Equal(VerificationStatus.Pending, factory.VerificationStatus);
            Assert.Null(factory.VerificationReviewedByUserId);
            Assert.Null(factory.VerificationReviewedAtUtc);

            factory.Approve(adminId, Now);

            Assert.Equal(VerificationStatus.Approved, factory.VerificationStatus);
            Assert.Equal<Guid?>(adminId, factory.VerificationReviewedByUserId);
            Assert.Equal<DateTime?>(Now, factory.VerificationReviewedAtUtc);
            Assert.Null(factory.VerificationRejectionReason);
        }

        [Fact]
        public void RejectionRequiresReviewerReasonAndValidReviewTime()
        {
            var factory = NewSubmittedFactory();
            var adminId = Guid.NewGuid();

            Assert.Throws<DomainException>(() => factory.Reject(Guid.Empty, "Reason", Now));
            Assert.Throws<DomainException>(() => factory.Reject(adminId, " ", Now));
            Assert.Throws<DomainException>(() => factory.Reject(adminId, "Reason", Now.AddTicks(-1)));

            Assert.Equal(VerificationStatus.Pending, factory.VerificationStatus);
            Assert.Null(factory.VerificationReviewedByUserId);
            Assert.Null(factory.VerificationRejectionReason);

            var reviewedAt = Now.AddMinutes(1);
            factory.Reject(adminId, "  Missing document  ", reviewedAt);

            Assert.Equal(VerificationStatus.Rejected, factory.VerificationStatus);
            Assert.Equal("Missing document", factory.VerificationRejectionReason);
            Assert.Equal<Guid?>(adminId, factory.VerificationReviewedByUserId);
            Assert.Equal<DateTime?>(reviewedAt, factory.VerificationReviewedAtUtc);
        }

    }
}
