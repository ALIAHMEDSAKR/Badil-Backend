# Badil Domain Reconciliation — SRS v3.0

**Source examined:** `VS2AI Context Export`, generated 2026-12-16 06:35:42  
**Export branch/commit:** `Ahmed_Branch` / `2e71ce26e718de41f6840f1d9b313ad4bd1db873`  
**Authority:** `PROJECT_CONTEXT.md` / SRS v3.0 (2026-12-04), accepted decisions D-022--D-046.  
**Scope:** Domain entities, enums, value objects and domain event. No EF Core, Application handlers, Controllers or Migrations are included in this patch.

## 1. Findings in the supplied source

| SRS / guide rule | Existing file | Finding | Proposed change |
|---|---|---|---|
| §5 Enums: RequestStatus = Open / Closed / Locked | `Enums/RequestStatus.cs` | `Fulfilled` is still present. | Remove `Fulfilled`. |
| §2 Post-MVP boundary | `Entities/SampleRequest.cs`, `Enums/SampleStatus.cs` | Sample Requests are still active Domain types although the workflow is explicitly post-MVP. | Remove both from the active MVP Domain model; retain the future-feature note. |
| §7 Geography: FactoryProfile exclusively owns location | `Entities/Offer.cs` | Offer has a separate `GeoLocation Location`. | Remove it; use the owning `FactoryProfile.Location` in queries/handlers. |
| §7 Geography: FactoryProfile exclusively owns location | `Entities/Request.cs` | Request has `PreferredLocation`. | Remove it; use the owning `FactoryProfile.Location`. |
| §7 Geography: Request/SavedSearch RadiusKm nullable and not applied in MVP | `Entities/Request.cs`, `Entities/SavedSearch.cs` | Both use non-nullable `int`; Request constructor and update require a radius. | Make nullable (`int?`); do not use it in MVP filtering/ranking/eligibility. |
| §7 Geography: Haversine, Earth radius 6371.0088 km | `ValueObjects/GeoLocation.cs` | Validates coordinates but cannot calculate distance. | Add `DistanceKmTo`. |
| §7 Units: only Kg↔Ton and Liter↔CubicMeter | Missing Domain utility | No explicit reusable converter exists. | Add `MeasurementUnitConverter`; reject cross-dimension conversions and Piece conversions. |
| §7 Offer lifecycle | `Entities/Offer.cs` | `MarkSold` currently permits Available/full-quantity offers to be marked Sold. | Permit Sold only at zero remaining quantity and after all related Deals are terminal. |
| §7 Offer close rule | `Entities/Offer.cs` | `Close` does not guard against non-terminal Deals, including Proposed. | Require Application to pass the result of the outstanding-Deal check into `Close`. |
| D-011 / §7 listing lock rules | `Entities/Offer.cs`, `Entities/Request.cs` | `Unlock()` clears any lock reason. Reactivation could therefore clear a Moderation lock. | Require the caller to provide the expected lock reason; reactivation must pass `OwnerSuspended`. |
| §7 matching | `Entities/Match.cs` | Rejects equal OfferId and RequestId values, even though they are IDs from different entity sets. | Remove this unrelated comparison; enforce one pair with a unique database index. |
| §8 partial-quantity and idempotent reservation | `Entities/Deal.cs`, `Entities/Offer.cs` | Deal status and inventory update are not represented as a one-time coordinated operation. | Record reservation/release timestamps on Deal; update Deal and Offer atomically in Application. |
| §8 deal time windows | `Entities/Deal.cs` | Only `InspectionDeadlineUtc` exists. Proposal, deposit and shipping windows are absent. | Add deadlines and transition methods that receive UTC times/deadlines from Application settings. |
| §8 completion event | `Events/DealCompletedEvent.cs`, `Common/Entity.cs` | Event class is empty/internal and Entities do not collect domain events. | Add `IDomainEvent`, an Entity event collection, and a public `DealCompletedEvent`; raise it on both completion paths. |
| §8 Escrow rule | `Entities/EscrowPayment.cs` | MVP constructor creates Pending and requires a later Hold transition. | MVP constructor creates a Held record only after gateway Hold succeeds. Keep enum Pending for a future provider workflow. |
| §8 disputes with notes | `Entities/Dispute.cs` | Resolution has no notes field or notes parameter. | Add `ResolutionNotes`, require it on resolution and preserve resolver/time. |
| §9 retry-safe notifications and deep links | `Entities/Notification.cs` | No idempotency/event key or deep-link property. | Add `EventKey` and an internal `DeepLink`; enforce `(UserId, EventKey)` uniqueness in EF configuration later. |
| §4 time abstraction | `Entities/RefreshToken.cs` | `IsExpired` reads `DateTime.UtcNow` directly. | Replace it with `IsExpiredAt` / `IsActiveAt` using a supplied UTC time from Application (`TimeProvider`). |
| §5 DealCompleted event / domain model | `Entities/Deal.cs` | Completing directly changes status but raises no event. | Raise `DealCompletedEvent` on buyer acceptance and seller-win dispute resolution. |
| Entity base consistency | `Common/Entity.cs` | Explicit-ID constructor throws `Exception` rather than `DomainException`. | Use `DomainException`; add domain-event support. |

## 2. Entities that are broadly aligned

These files did not require a structural change in this pass, based on the current SRS baseline:

- `Entities/MaterialCategory.cs` — active/inactive category behavior is present. Unique name and no deletion while referenced remain database/Application concerns.
- `Entities/OfferImage.cs` — stored filename and sort order are present. Public storage, random file naming, size/content validation remain Infrastructure concerns.
- `Entities/VerificationDocument.cs` — factory reference, document type, stored filename and upload time are present. Private storage/access control remains Infrastructure/API responsibility.
- `Entities/Message.cs` — conversation-scoped sender/body/read time are present. Participant authorization, paging and REST polling remain Application/API responsibilities.
- `Entities/UserSettings.cs` — the four documented user alert preferences are present. Admins must not be given factory preferences; enforce account type at Application level.
- `Entities/PlatformSetting.cs` — key/value/description/editor/time are present. Typed settings, defaults, cache and auditing are not Domain responsibilities.
- `Entities/AuditLog.cs` — actor/action/entity/details/IP/correlation/time are represented. Append-only behavior, redaction and writing inside the command transaction belong to the Application/Infrastructure pipeline.
- `Entities/FactoryProfile.cs` — owns city and location and represents verification state. Review-time ordering checks were added; document existence and active/approved authorization remain Application checks.
- `Entities/AdminProfile.cs` — shared Identity key and Owner/password-change state are present. This patch also enforces that non-owner admins have an inviter.

## 3. Changes included in this patch

- Reconciled `Offer`, `Request`, `SavedSearch`, `Deal`, `EscrowPayment`, `Dispute`, `Notification`, `RefreshToken`, `AdminProfile`, `FactoryProfile`, `Match`, and `Conversation`.
- Updated `RequestStatus`.
- Added `IDomainEvent` and `MeasurementUnitConverter`.
- Added Haversine distance calculation to `GeoLocation`.
- Replaced the empty DealCompleted event with a typed event.
- Updated `Entity` to collect/clear domain events and use `DomainException`.
- Marked `SampleRequest` and `SampleStatus` for removal from the active MVP Domain model.

## 4. Cross-aggregate rules still belong in Application

An Entity must not query SQL Server or load other aggregates. The following rules are not safely enforceable by a single Entity and must be enforced by the corresponding handler plus database constraints:

1. A factory must be active and Approved before it creates an Offer/Request, starts a Conversation or proposes a Deal.
2. A buyer cannot propose against its own Offer; Offer availability, category, unit compatibility, minimum order and remaining quantity must be rechecked by the handler.
3. On acceptance, `Offer.Reserve(...)` and `Deal.Accept(...)` must be saved in one database transaction and protected by SQL Server rowversion; otherwise a partial update is possible.
4. On cancellation/refund, call `Offer.Release(...)` and `Deal.MarkInventoryReservationReleased(...)` in the same transaction. Check `Deal.NeedsInventoryReservationRelease` first. This is the one-time restoration guard.
5. Before closing an Offer, query for any non-terminal Deal, including Proposed, then pass the result to `Offer.Close(...)`.
6. Before marking an Offer Sold, query for remaining active Deals and pass the result to `Offer.MarkSold(...)`.
7. The refund/release of Escrow, Deal state, Dispute state and Offer inventory must be committed atomically.
8. Enforce these unique constraints later in EF Core: FactoryProfile.UserId; (OfferId, RequestId) for Match; the listing + initiating factory conversation key; EscrowPayment.DealId; Dispute.DealId; (UserId, EventKey) for Notification.
9. Enforce one-to-one optional profiles from Identity User to FactoryProfile/AdminProfile/UserSettings in Infrastructure. Admin accounts must not have FactoryProfile.
10. Restrict verification papers to private storage and authorized download endpoints; Domain stores only their metadata/reference.

## 5. Persistence impact to account for before the first Migration

The patch changes the future schema and EF mapping:

- Remove `Offer.Location` and `Request.PreferredLocation`.
- `Request.RadiusKm` and `SavedSearch.RadiusKm` become nullable.
- Remove the `Fulfilled` RequestStatus enum value.
- Add Deal deadline/timestamp fields: proposal expiry, deposit deadline, shipping deadline, acceptance/funding/shipping/delivery/completion/cancel/refund times, inventory-reserved/released times, and admin-review decision metadata.
- Add `Dispute.ResolutionNotes`.
- Add `Notification.EventKey` and `Notification.DeepLink`.
- `EscrowPayment.HeldAtUtc` becomes required for MVP Held rows.
- EF must ignore `Entity.DomainEvents` (and any event backing state) when configuring persistent entities. RowVersion remains a SQL Server concurrency token for Offer and Deal.
- Store enums as strings, money as `decimal(18,2)`, timestamps in UTC and GeoLocation as SQL Server geography SRID 4326 in Infrastructure.

These are intentional model changes. Do not generate a migration from the old model and then apply it; first finish Entity review, then configure EF against the reconciled model.

## 6. API/Application call sites to update later

The patch intentionally changes Domain method signatures. When feature handlers are introduced, update them to use:

- `Offer(...)` without a Location argument.
- `Request(...)` without PreferredLocation; RadiusKm is optional and not an MVP filter.
- `Offer.Close(hasNonTerminalDeals, utcNow)`.
- `Offer.MarkSold(hasActiveDeals, utcNow)`.
- `Offer.Unlock(expectedReason, utcNow)` and `Request.Unlock(expectedReason)`.
- `Deal(...)` with `proposalExpiresAtUtc`.
- `Deal.Accept(acceptedAtUtc, depositDeadlineUtc)`.
- `Deal.MarkEscrowFunded(fundedAtUtc, shippingDeadlineUtc)`.
- `Deal.MarkShipped(shippedAtUtc)`.
- `Deal.ConfirmDelivery(deliveredAtUtc, inspectionDeadlineUtc)`.
- `Deal.AcceptInspection(completedAtUtc)`.
- `Deal.RaiseDispute(reason, raisedAtUtc)`.
- `Deal.Cancel(reason, cancelledAtUtc)` / `Deal.Refund(refundedAtUtc, reason)`.
- `Deal.ResolveAdminReview(adminUserId, decision, notes, reviewedAtUtc)`.
- `EscrowPayment(dealId, amount, heldAtUtc)` only after the gateway Hold succeeds.
- `Dispute.Resolve(adminUserId, resolution, notes, resolvedAtUtc)`.
- `Notification(...)` with `eventKey` and optional internal `deepLink`.
- `RefreshToken.IsActiveAt(timeProvider.GetUtcNow().UtcDateTime)`.

## 7. Verification status

The source archive is a VS2AI text export, not a working Git checkout. The current environment does not have the .NET SDK, so `dotnet build` and tests could not be run here. Treat this as a source patch prepared for application and local verification, not as a tested build. After applying it, run the Domain/solution build, add Domain unit tests for the invariants, and only then proceed to EF configurations and migrations.


### Deadline handling note

The Domain stores the proposal/deposit/shipping/inspection deadlines. Proposal acceptance and escrow funding enforce their respective pre-funding cut-offs. For funded shipping/inspection windows, the scheduled job flags overdue Deals; after an Admin chooses Continue, the normal state transition remains possible. The Application handlers must still check the appropriate policy/deadline and admin-review state. This keeps the job's "flag for human decision" behavior from becoming an irreversible Domain rejection.
