# Just Cool It website

Public store for CoolCote plus a private admin site (pilots, orders, finance, users).

- `backend/`: .NET 10 API (EF Core, Postgres, ASP.NET Identity with cookie sessions)
- `frontend/`: React 19 + Vite + TypeScript + Tailwind + TanStack Query

## Run it locally

Needs Docker, .NET 10 SDK and Node 24. Copy `.env.example` to `.env` and fill in the values (never commit `.env`).

```bash
docker compose up -d
cd backend && dotnet run --project ForeverSky.Api --launch-profile http
cd frontend && npm install && npm run dev
```

Open http://localhost:5173 (store) or http://localhost:5173/admin (admin).
The API applies migrations and seeds test users on startup in Development.

| User | Role | Password |
|---|---|---|
| owner@local.test | Owner | LocalDevPassword1 |
| admin@local.test | Admin | LocalDevPassword1 |
| viewer@local.test | Viewer | LocalDevPassword1 |

API docs (Development only): http://localhost:5080/scalar

## Checks before a PR

```bash
cd backend && dotnet build -warnaserror && dotnet test
cd frontend && npm run lint && npm run typecheck && npm test && npm run build
```

## Roles and permissions

Endpoints ask for a permission, never a role. The map lives in
`backend/ForeverSky.Api/Security/Permissions.cs`. To add a role, add it to
`backend/ForeverSky.Domain/Users/Roles.cs` and list it on the permissions it should have.
A test fails if any endpoint has neither a permission nor `[AllowAnonymous]`.

## Database changes

```bash
cd backend
dotnet ef migrations add <Name> -p ForeverSky.Data -s ForeverSky.Api -o Migrations
```
