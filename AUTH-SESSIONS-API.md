# Active session API

All routes require `Authorization: Bearer <access token>`. The server obtains the user ID and current session ID from the validated JWT (`sub` and `sid`); clients do not supply either value. Revoking a session also revokes its refresh tokens. The `sid` check on protected requests rejects access tokens for revoked sessions.

## List sessions

`GET /api/auth/sessions` returns `200 OK` with active, unexpired sessions owned by the caller. Example:

```json
[
  {
    "id": "d09d8324-d7c4-4441-a5ab-fc421bc1e80b",
    "createdAt": "2026-12-06T08:00:00Z",
    "expiresAt": "2027-01-05T08:00:00Z",
    "lastActiveAt": "2026-12-06T08:15:00Z",
    "userAgent": "Example browser description",
    "isCurrent": true
  }
]
```

`userAgent` is untrusted descriptive text, truncated to 256 characters. Older sessions can have `null` for `userAgent` or `lastActiveAt`. Activity is persisted at most once every five minutes per session during authenticated requests.

## Revoke a session

`DELETE /api/auth/sessions/{id}` returns `204 No Content` on success. It returns `404` for a missing, expired, revoked, or another user's session. Revoking the current session clears the browser refresh cookie; its access token is rejected on later protected requests.

## Sign out other sessions

`POST /api/auth/sessions/revoke-others` returns `204 No Content`. It revokes all other sessions owned by the caller while preserving the session identified by the authenticated JWT `sid` claim.

## Migration

After configuring a database connection, from the repository root:

```powershell
dotnet ef database update 20261205163913_AddAuthSessionMetadata --project .\JobHunting.Infrastructure --startup-project .\JobHunting --configuration Release
```

The migration adds nullable `UserAgent` and `LastActiveAt` columns and an index to `tblAuthSession`. Existing session rows remain valid. Review the target connection before applying it.
