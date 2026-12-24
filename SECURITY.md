# Security policy

## Reporting a vulnerability

Do **not** open a public issue for a security problem.

Use GitHub's private vulnerability reporting: open the **Security** tab of this repository and choose
**Report a vulnerability**. That channel is private to the repository owner.

Include the affected endpoint or file, the steps to reproduce, and the impact you believe it has. A
proof of concept helps; a patch does not — external contributions are not accepted (see
[CONTRIBUTING.md](CONTRIBUTING.md)).

## Scope

In scope: authentication and session handling, authorisation and role checks, form schema validation,
file and proof uploads, injection, and anything that exposes another user's data.

Out of scope: findings that require a compromised host or database, missing hardening headers with no
demonstrated impact, and reports produced only by an automated scanner with no working reproduction.

## Known posture

The system is a work in progress and is not hardened for public exposure:

- Identity stores are in-memory singletons; there is no durable store yet.
- `IEmailSender` logs the sign-in link in Development and throws elsewhere, so emailed links do not
  deliver outside Development until SendGrid is wired.
- The system console at `/sys` keeps tokens in `sessionStorage`, which is acceptable only for a
  development console.
- SQL Server is unverified on the development machine; the SQL seeder is tested against SQLite only.

Treat a deployment as internal until these are addressed.
