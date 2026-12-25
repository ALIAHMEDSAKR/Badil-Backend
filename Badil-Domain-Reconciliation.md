# Badil Domain Reconciliation — SRS v3.0

**Baseline reviewed:** VS2AI source export generated 2026-12-16 06:35:42  
**Baseline branch/commit:** `Ahmed_Branch` / `2e71ce26e718de41f6840f1d9b313ad4bd1db873`  
**Authoritative requirements:** `PROJECT_CONTEXT.md`, SRS v3.0 (2026-12-04), accepted decisions D-022–D-046.  
**Review scope:** Domain entities, enums, value objects and domain events, plus the Application/Infrastructure responsibilities needed to enforce cross-aggregate rules.

> This document records the differences found in the supplied baseline and the intended reconciliation. It is not a claim that the whole MVP feature set or EF persistence layer has been implemented.

## 1. Reconciliation findings

| SRS / guide rule | Baseline file | Finding in baseline | Reconciliation / required responsibility |
|---|---|---|---|
| RequestStatus is Open / Closed / Locked | `Enums/RequestStatus.cs` | `Fulfilled` existed but is not an MVP status. | Remove `Fulfilled` from the MVP enum. A Deal does not auto-close a Request. |
| Sample Request is post-MVP | `Entities/SampleRequest.cs`, `Enums/SampleStatus.cs` | Future-work types existed in the Domain source. | Keep them only as clearly inactive future scaffolding, if desired. Do not add an MVP endpoint, handler, table, migration or workflow for them. The SRS explicitly permits the model to mention this future feature; this review does **not** claim these source files were deleted. |
| FactoryProfile exclusively owns City / GeoLocation | `Entities/Offer.cs`, `Entities/Request.cs` | Offer had its own location and Request had a preferred location. | Remove listing-owned locations. Search, matching and transport calculations must use the owning `FactoryProfile.Location`. |
| Request/SavedSearch RadiusKm nullable and unused in MVP | `Entities/Request.cs`, `Entities/SavedSearch.cs` | Radius was non-nullable and Request required it. | Make radius nullable (`int?`). Do not collect it, filter, rank or reject results by radius in MVP. |
| Haversine distance uses Earth radius 6371.0088 km | `ValueObjects/GeoLocation.cs` | Coordinate validation existed without the required distance method. | Add `DistanceKmTo` using Haversine and radius `6371.0088`. Test known distances and coordinate order at the persistence boundary. |
| Unit conversion is limited to compatible pairs | Missing Domain utility | No reusable conversion utility existed. | Add `MeasurementUnitConverter` for Kg↔Ton and Liter↔CubicMeter. Reject cross-dimension and Piece conversions. |
| Offer status reflects reservation state | `Entities/Offer.cs` | Sold/Reserved transitions did not fully encode the SRS lifecycle. | Proposed Deal reserves nothing. Acceptance reserves once. Positive uncommitted stock means Available; zero stock with active reservations means Reserved; Sold only after all reservations are completed. |
| Offer close requires no nonterminal Deals | `Entities/Offer.cs` | Close did not account for Proposed and other active Deals. | Application queries for all nonterminal Deals, including Proposed, then passes that result into the Domain close operation. |
| Owner suspension must not clear moderation locks | `Entities/Offer.cs`, `Entities/Request.cs` | Unlock could clear a lock without checking its reason. | Unlock must require the expected `LockReason`. Reactivation may unlock only `OwnerSuspended` listings. |
| Match uniqueness is an Offer/Request pair | `Entities/Match.cs` | Equal GUID values across different entity sets were rejected even though they are unrelated IDs. | Remove that invalid equality check. Enforce unique `(OfferId, RequestId)` in the database. |
| Partial-quantity Deal reservation is one-time | `Entities/Deal.cs`, `Entities/Offer.cs` | Deal and Offer did not carry explicit one-time reservation/release markers. | Add reservation/release markers and guard methods. Application must update Offer and Deal atomically. |
| Deal lifecycle and deadlines follow SRS | `Entities/Deal.cs` | Only the inspection deadline was represented; required proposal/deposit/shipping timestamps and windows were missing. | Add the agreed deadline/timestamp state and pass UTC values/settings from Application. Enforce the applicable cutoff in the command handler and Domain transition. |
| Escrow is created only after successful gateway hold | `Entities/EscrowPayment.cs` | Constructor created Pending and required a later Hold transition for the MVP simulation. | Create an MVP EscrowPayment in Held state only after the gateway hold succeeds. Keep Pending only for a future provider workflow. Commit the Escrow and Deal transition atomically. |
| Dispute resolution stores admin notes | `Entities/Dispute.cs` | No resolution-notes field/argument existed. | Add `ResolutionNotes`; require and store notes with resolver and resolution time. |
| Deal completion raises a Domain event | `Entities/Deal.cs`, `Events/DealCompletedEvent.cs`, `Common/Entity.cs` | Event was empty/internal and entities did not collect Domain events. Completion did not raise the required event. | Add `IDomainEvent`, an Entity event collection/clear operation, a public `DealCompletedEvent`, and raise it on both successful completion paths. Publish after transaction commit. |
| Notifications are retry-safe and deep-linkable | `Entities/Notification.cs` | No event/idempotency key or deep-link property existed. | Add `EventKey` and `DeepLink`. Enforce unique `(UserId, EventKey)` in Infrastructure. |
| Domain time logic is deterministic | `Entities/RefreshToken.cs` | `IsExpired` read `DateTime.UtcNow` directly. | Replace with time-parameter methods such as `IsExpiredAt` / `IsActiveAt`; Application supplies time from `TimeProvider`. |
| Domain invariant failures use a domain exception | `Common/Entity.cs` | Explicit-ID constructor threw a generic `Exception`. | Throw `DomainException` and keep Domain independent of external packages. |

## 2. Other entities reviewed

The following entities were broadly aligned with the supplied SRS model; their remaining authorization, persistence or operational responsibilities do not belong solely in the entity:

- `MaterialCategory`: active/inactive state is represented. Unique name and no-delete-when-in-use belong in Infrastructure/Application.
- `OfferImage`: stored filename and sort order are represented. File content/size validation, safe random names and public storage belong in API/Infrastructure.
- `VerificationDocument`: factory, document type, stored filename and upload time are represented. Private storage and authorized download belong in API/Infrastructure.
- `Message`: conversation, sender, body and read time are represented. Participant authorization and paging belong in Application/API.
- `UserSettings`: the four documented alert preferences are represented. Admin accounts must not be given factory alert settings; enforce account type in Application.
- `PlatformSetting`: key/value/editor/time are represented. Typed settings, defaults, cache invalidation and auditing belong in Application/Infrastructure.
- `AuditLog`: actor/action/entity/details/IP/correlation/time are represented. Append-only enforcement, redaction and transaction coupling belong in Infrastructure/Application.
- `FactoryProfile`: owns City/GeoLocation and verification state. Document completeness and Approved-factory authorization are Application checks.
- `AdminProfile`: represents Owner and password-change state. Admin invitation/deactivation rules and Owner-only authorization are enforced by Application/API.

## 3. Cross-aggregate rules that must be enforced outside Domain entities

Entities must not query SQL Server or load other aggregates. The corresponding handlers, transaction boundary and database constraints must enforce:

1. Only active, Approved factories may create marketplace listings, start listing conversations or propose Deals.
2. A buyer cannot propose against its own Offer. Recheck availability, unit compatibility, minimum order and remaining quantity in the handler.
3. On acceptance, `Offer.Reserve(...)` and `Deal.Accept(...)` must commit in one transaction and use SQL Server rowversion/concurrency handling.
4. On cancellation/refund, release stock only when the Deal says a reservation exists and has not already been released. Save the Deal marker and Offer quantity in the same transaction.
5. Before closing an Offer, query for every nonterminal Deal, including Proposed. Before marking it Sold, verify that no active reservation remains.
6. Escrow settlement, Deal status, Dispute resolution and inventory restoration must be atomic and idempotent.
7. Only Admin may resolve or clear an admin-review flag. The flag itself must not change DealStatus. Terminal Deals are immutable.
8. Add unique database constraints for FactoryProfile.UserId; `(OfferId, RequestId)` Match; listing + initiating-factory Conversation key; EscrowPayment.DealId; Dispute.DealId; and `(UserId, EventKey)` Notification.
9. Enforce optional one-to-one User profiles and ensure Admin accounts do not also have FactoryProfiles.
10. Keep verification files outside the public web root and authorize every download.

## 4. Persistence impact before the first migration

The reconciled Domain model requires matching EF Core configuration before any migration is generated:

- Remove listing-level Offer/Request geography columns; use FactoryProfile geography only.
- Make Request.RadiusKm and SavedSearch.RadiusKm nullable; remove RequestStatus.Fulfilled.
- Map Deal deadline, lifecycle timestamp, inventory reservation/release and review-decision metadata.
- Map Dispute.ResolutionNotes and Notification.EventKey/DeepLink.
- Ensure MVP Held Escrow rows have a HeldAtUtc value and a unique DealId.
- Ignore `Entity.DomainEvents` in EF mapping.
- Configure Offer and Deal RowVersion as SQL Server concurrency tokens.
- Store enums as strings, money as `decimal(18,2)`, timestamps as UTC, and FactoryProfile location as SQL Server `geography` SRID 4326.

Do not create/apply migrations against the unreconciled model. The reviewed source export did not include EF mappings/migrations, so those persistence changes must be checked separately when Infrastructure persistence is introduced.

## 5. Application call-site changes required by the reconciled signatures

When the relevant feature handlers are implemented, they must use the corresponding updated Domain APIs:

- Construct Offer without a location; construct Request without a preferred location and with nullable RadiusKm.
- Pass the outstanding-Deal check and UTC time into Offer close/sold operations.
- Pass the expected lock reason when unlocking Offer/Request.
- Supply proposal expiry and the relevant UTC timestamps/deadlines to Deal transitions.
- Create `EscrowPayment(dealId, amount, heldAtUtc)` only after successful gateway Hold.
- Pass admin ID, resolution notes and UTC time to Dispute resolution.
- Supply Notification event key and optional internal deep link.
- Call RefreshToken time-aware methods using `TimeProvider.GetUtcNow().UtcDateTime`.

## 6. Ahmed task — Validation, errors, logging and CI closeout

The branch work and local verification reported by the developer cover the requested task checks:

- FluentValidation behavior runs validators asynchronously and stops the handler when validation fails.
- API integration test verifies invalid Ping input returns HTTP 400 with field-level errors.
- API integration test verifies an unexpected exception returns HTTP 500 without exposing internal exception details in the response. Stack traces remain in server logs only.
- LoggingBehavior records MediatR request name and elapsed duration.
- Correlation ID was verified to remain the same across the HTTP request and MediatR log entries.
- Serilog Console and rolling-file output were manually verified.
- CI workflow runs restore, Release build and tests on pushes and pull requests targeting main; the developer reported a green GitHub Actions run.

**Reported local test result:** 7 tests passed, 0 failed, 0 skipped. These are the developer's local results; this document does not claim to have executed the code in this review environment.

## 7. Verification and review limitations

- The Domain findings were derived from the supplied VS2AI export at commit `2e71ce26...`, then reconciled in the task branch. This is a source review, not a live checkout inspection.
- Build/test success and CI success were reported by the developer after applying the changes.
- The final transitive NuGet vulnerability audit should be run against the final branch state after the `System.Security.Cryptography.Pkcs` update; do not infer a clean audit solely from a successful build.
- EF mappings, migrations, Application handlers and database constraints are outside the source-export scope and remain follow-up implementation responsibilities, not proof of completed end-to-end marketplace flows.
