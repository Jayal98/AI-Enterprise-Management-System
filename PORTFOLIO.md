# Enterprise Order Management System

An original portfolio demonstration for order intake, review and approval. All data is fictional. This is not production software or code from an employer.

## Features
- Angular standalone UI with order queue, status filters and dashboard counts
- ASP.NET Core REST API with JWT authentication and manager/viewer authorization
- SQL Server persistent order data, parameterized queries and transactional audit records
- Optional generative AI insights using aggregate counts only, with a rule-based fallback
- Pending-only transitions to Approved or Rejected, enforced server-side

## Run locally
Requirements: .NET 8 SDK, Node.js 20, SQL Server (for example Developer Edition), an empty SQL database.

1. Execute `schema.sql` once against your empty database.
2. Configure the backend environment variables (use unique strong demo passwords, not real credentials):
   - `ConnectionStrings__Orders`: SQL Server connection string
   - `Jwt__Key`: random secret at least 32 bytes long
   - `Demo__ManagerPassword`, `Demo__ViewerPassword`: demo passwords
3. Run `dotnet restore` then `dotnet run --urls http://localhost:5000`.
4. In a separate terminal, run `npm install` then `npm start`.
5. Open http://localhost:4200. Sign in as `manager` or `viewer` with the configured password.

Optional AI: configure `AI__Endpoint` (trusted chat-completions HTTPS endpoint), `AI__Key`, and `AI__Model`. No secrets are committed. AI usage may incur provider charges; leave these unset for free rule-based insights.

## API
| Method | Route | Access |
|---|---|---|
| POST | /api/login | Public, rate limited |
| GET | /health | Public |
| GET | /api/orders | Authenticated |
| GET | /api/orders/{id} | Authenticated |
| POST | /api/orders | Manager |
| PATCH | /api/orders/{id} | Manager |
| GET | /api/insights | Authenticated |

## Manual validation checklist
- Wrong password returns 401; unauthenticated orders returns 401.
- Manager can create a pending order and approve or reject it.
- Viewer can read orders but receives 403 for mutations.
- Repeating a decision on a completed order returns 409.
- Confirm the audit row has the correct actor and decision.
- Verify UI filter/counts and the fallback summary.
- Verify failed AI requests do not prevent rule-based summaries.

## Scope
Demo only: environment-configured users rather than a production identity provider, no password database, no refresh-token flow, no TLS configuration, and no hosted SQL instance. Build and integration testing must be completed in an environment with the required runtimes and database.
