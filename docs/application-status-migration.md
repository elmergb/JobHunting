# Application status migration

The `SimplifyApplicationStatus` EF migration changes the integer values stored in `JobApplications.Status` and `StatusChange.FromStatus` / `ToStatus`. Apply it before deploying the updated API and frontend. Take a database backup first, and deploy the API and frontend together so clients do not interpret old integer values with the new enum.

| Previous status | New status | Closure reason |
| --- | --- | --- |
| Wishlist | Wishlist | — |
| Applied | Applied | — |
| PhoneScreen, Technical, Onsite | Interview | — |
| OfferReceived | Offer | — |
| Accepted | Closed | Accepted |
| Declined | Closed | Declined |
| Rejected | Closed | Rejected |
| Withdrawn | Closed | Withdrawn |

The migration copies each old numeric value to nullable `LegacyStatus`, `LegacyFromStatus`, and `LegacyToStatus` before remapping it. It also copies terminal outcomes into `ClosureReason`, `FromClosureReason`, and `ToClosureReason`. Existing history rows and their timestamps remain in place. The legacy columns preserve which interview stage each existing row originally represented; they are intentionally retained after deployment.

The `Down` migration restores original values for pre-migration rows from those legacy columns. Rows created after migration have no legacy value and map Interview to old PhoneScreen, Offer to old OfferReceived, and Closed to the corresponding old terminal status (or Withdrawn when no reason was supplied). For an exact rollback after new writes, restore the database backup instead.

API status codes are now `Wishlist=0`, `Applied=1`, `Interview=2`, `Offer=3`, `Closed=4`. Optional closure reason codes for Closed are `Accepted=0`, `Declined=1`, `Rejected=2`, `Withdrawn=3`. The status update request accepts `newStatus`, optional `reason`, and optional `closureReason`. Responses include `closureReason`. Older clients sending numeric status codes must be upgraded at deployment.
