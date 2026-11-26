# API Reference

Development OpenAPI and Scalar are served at `/openapi/v1.json` and `/scalar/v1`. Business endpoints are under `/api/v1`. Send `Authorization: Bearer <accessToken>` after signing in.

| Method and path | Access and payload |
| --- | --- |
| POST `/auth/login` | Anonymous. Send `email` and `password`. Returns `accessToken`, `expiresAt` and `user`. |
| GET `/auth/me` | Authenticated user profile. |
| POST `/claims` | Claimant. Send `type`, `incidentDate`, `description` and integer `claimedAmount`. |
| GET `/claims` | Scoped list with optional `status`, `page` and `pageSize`. |
| GET `/claims/{id}`, `/claims/{id}/history` | Owning claimant or same-market officer. |
| POST `/claims/{id}/assign` | Same-market officer. No body. |
| POST `/claims/{id}/assess` | Assigned officer. Send `amount` as minor units or null. |
| POST `/claims/{id}/request-information`, `/claims/{id}/reject` | Assigned officer. Send `text`. |
| POST `/claims/{id}/information-response` | Owning claimant. Send `text`. |
| POST `/claims/{id}/approve`, `/claims/{id}/settle` | Assigned officer. Send positive `amount` in minor units. |
| GET `/dashboard/summary` | Market-scoped officer dashboard. |

For example, a claimant can send `{"type":"Motor","incidentDate":"2026-11-01","description":"Synthetic incident","claimedAmount":15000}`. A valid submission returns HTTP 201 with the details and a Location header. Failed validation returns 400, invalid credentials return 401, a disallowed role or assignment returns 403, an out-of-scope claim returns 404, and a conflicting transition returns 409.

`GET /health` is an anonymous process liveness check. SQLite and Kafka are verified separately.
