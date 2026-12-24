# ShiftSwap

Employees request leave and swap shifts. Managers approve. The app checks rest time, weekly hours and leave, even when two managers approve at the same moment.

Built with .NET 10, PostgreSQL and Vue 3. "Tall & Kopp", the café chain in the demo, is invented.

![The weekly schedule as a manager sees it](docs/schedule.png)

| Manager inbox | Asking for a swap | On a phone |
|---|---|---|
| ![Inbox with a request that breaks the rest rule](docs/inbox.png) | ![Swap form](docs/swap.png) | ![Schedule on a phone](docs/phone.png) |

## Run it

You need Docker.

```bash
docker compose up --build
```

Open http://localhost:8080 and choose **Try as employee** or **Try as manager**. The API reference is at http://localhost:8080/docs.

The demo data is four weeks of shifts around the day you first start it. To start over, run `docker compose down -v`. On the very first start, EF Core logs one failed query while it checks for its migrations table. That is expected.

**See the hard part:** sign in as manager, open the inbox and approve one of the two swaps that give Amira an extra shift. Each is fine alone, but together they make 48 hours, so the other one is now blocked.

All demo accounts use the password `Demo-2026!`: `elin@`, `oskar@`, `amira@`, `viktor@`, `sofia@` (manager) and `henrik@` (manager) in Södermalm, and `noor@`, `emil@`, `saga@` and `linnea@` (manager) in Vasastan, all at `tallochkopp.example`.

## Architecture

```
src/ShiftSwap.Domain/          entities, status flow, scheduling rules (no dependencies)
src/ShiftSwap.Infrastructure/  EF Core, migrations, row locks, demo data
src/ShiftSwap.Api/             endpoints, login, one folder per feature
web/                           Vue app
tests/                         unit tests, and API tests on a real Postgres
```

In production the API serves the built Vue app: one container, one URL, no CORS.

**Rules.** Each rule is a class that implements `IScheduleRule` and gets one person's schedule *as it would look after the change*. Swaps, shift edits and leave all go through the same validator, which returns every broken rule. To add a rule, write the class and register it in `SchedulingSetup`.

**Two approvals at once.** Each approval can be valid alone and still clash with the other. So approving a swap:

1. opens a transaction
2. locks both employees, then the shifts, then the requests, always in id order
3. runs the rules again on what is now in the database
4. saves the shifts, the status and the audit entry together

The second approval waits at step 2 and then sees what the first one saved. Assigning a shift and approving leave take the same locks.

The lock is `FOR NO KEY UPDATE`, not `FOR UPDATE`. Saving an audit entry takes a weak lock on the manager's own row through its foreign key. With `FOR UPDATE`, two managers approving swaps that involve each other can deadlock. `ConcurrencyTests` covers this: it fails if you change the lock, and the other tests there fail if you remove it.

## Decisions and trade-offs

- **Row locks instead of serializable transactions.** The lock says exactly what is protected and callers never have to retry. The cost is that every new write path must remember to take it.
- **Rules only report problems the change is part of.** An old problem in the schedule doesn't block an unrelated swap.
- **Warnings are for managers only.** "Amira is on leave that day" would tell colleagues something private.
- **Changing a shift cancels its open swaps.** People agreed to a shift that no longer exists.
- **Shifts are soft-deleted**, so past swaps can still show them.
- **Nobody approves their own request.** A team with a single manager therefore can't approve that manager's leave.
- **A leave request can clash with a shift, but its approval can't.** The manager may want to move the shift first. Going over the balance is refused straight away.
- **Annual leave counts Mondays to Fridays**, per calendar year. That is simple, but it means weekend days are free, which a café with weekend shifts might not want.
- **Clock changes are handled.** Rest and hours use real elapsed time, so the night clocks go forward is an hour shorter.
- **No account lockout.** The demo logins are public, so anyone could lock everyone out. Sign-in is rate limited per address instead.
- **Migrations run at startup.** Good for one container. With several, I'd run them as a separate step.

## Develop

You need the .NET 10 SDK, Node 24 and Docker.

```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d db
```

```bash
dotnet run --project src/ShiftSwap.Api
```

```bash
npm --prefix web install && npm --prefix web run dev
```

The web app is then at http://localhost:5173.

### Tests

| What | Command |
|---|---|
| Rules, status flow, API and concurrency (needs Docker) | `dotnet test` |
| Web | `npm --prefix web test` |
| End to end, against a fresh `docker compose up` | `npm --prefix web run e2e` |

### Deploy

Any host that runs a Dockerfile and has Postgres will do. `railway.json` is included.

| Variable | Value |
|---|---|
| `DATABASE_URL` | `postgres://…` from the host |
| `Demo__Enabled` | `true` |
| `Demo__ResetAfterHours` | `24`, so a public demo cleans itself up |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` behind a proxy, for secure cookies and rate limits per visitor |
| `PORT` | `8080` |

`Scheduling__MinRestHours` (11) and `Scheduling__MaxWeeklyHours` (40) change the rules.
