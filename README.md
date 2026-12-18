# StackDuel Server

[![Quality gate status](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=coverage)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=sqale_rating)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Security Rating](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=security_rating)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Reliability Rating](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=reliability_rating)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Duplicated Lines (%)](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=duplicated_lines_density)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Security issues](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=software_quality_security_issues)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Maintainability issues](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=software_quality_maintainability_issues)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Reliability issues](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=software_quality_reliability_issues)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server) [![Lines of Code](https://sonarcloud.io/api/project_badges/measure?project=Stack-Duel_server&metric=ncloc)](https://sonarcloud.io/summary/new_code?id=Stack-Duel_server)

Backend for StackDuel, a competitive programming platform. Built with .NET.

## Requirements

- .NET 10 SDK
- docker

### Getting started

To get started with the project. You need a postgresql server and a message broker. You can use the docker compose file to spin this up. To do so run the command:

```
docker-compose up
```

### Configuration (user secrets)

The API reads its config from `dotnet user-secrets` locally — never put real credentials in `appsettings*.json`. Run the setup script for your platform and answer the prompts (press Enter to accept the shown default, or type `skip` to leave a key untouched):

```
./scripts/setup-user-secrets.sh       # macOS/Linux/Git Bash
./scripts/setup-user-secrets.ps1      # Windows PowerShell
```

Where each value comes from:

- **Auth0 Domain / Audience** — create an API in your Auth0 tenant (Applications → APIs); the API's Identifier is the Audience, and your tenant domain (e.g. `your-tenant.us.auth0.com`) is the Domain. This needs to match whatever `stackduel/web`'s `AUTH0_AUDIENCE` / `AUTH0_DOMAIN` are pointed at — this API validates tokens issued for that Audience.
- **Connection string** — defaults to the docker-compose Postgres above; only change it if you're pointing at a different database.
- **Judge0 BaseUrl / Host / ApiKey** — code execution runs through the Judge0 CE API via RapidAPI. Subscribe at [RapidAPI's Judge0 CE listing](https://rapidapi.com/judge0-official/api/judge0-ce), then use your RapidAPI key as `ApiKey`. The default `BaseUrl`/`Host` already match Judge0 CE's RapidAPI endpoint — you shouldn't need to change them.
- **MessageBus** — defaults to the docker-compose RabbitMQ above; only switch to `AzureServiceBus` if you're deliberately pointing at a real Service Bus namespace. In Azure, configure `MessageBus:AzureServiceBus:FullyQualifiedNamespace` and grant the workload's managed identity the Azure Service Bus Data Sender and Data Receiver roles. A connection string remains available for local development.


Java language-server support is separate and optional — `scripts/download-jdtls.sh` (or `.ps1`) downloads the language server and prints the additional `LanguageServer:*` user-secrets commands to run.

### Database migrations and seeding

Schema and data are both plain SQL scripts run by [DbUp](https://github.com/DbUp/DbUp) through the
`Data` CLI. There is no `dotnet ef` step and no EF Core migrations; EF is only the runtime query
layer.

Scripts live in four groups, each with its own journal table so one group can be applied, skipped,
or baselined without touching the others:

| Group | What it holds | Where it lives |
| --- | --- | --- |
| `schema` | Tables, indexes, constraints | `StackDuel.Data/Scripts/Schema` |
| `reference` | Lookup data the app cannot start without: permissions, roles, feature flags, tracks, languages, game modes, execution pipelines | `StackDuel.Data/Scripts/Reference` |
| `dev` | Sample data for working locally | `StackDuel.Data/Scripts/Dev` |
| `e2e` | Fixtures the Playwright suites assert against | `StackDuel.Data/Scripts/E2E` |

Every group also has a `Repeatable/` subfolder for scripts that must run on every pass instead of
once — see [Data that must be re-applied on every run](#data-that-must-be-re-applied-on-every-run).

Every group is embedded in the `Data` CLI, which is the only project that touches the database
schema. The API never migrates: run `migrate` yourself locally, the same way a deploy does.

The outbox relay publishes committed rows to the durable `outbox-events` queue in batches. An
`outbox-messages-available` wake-up triggers the Quartz job for low latency; a 30-second Quartz sweep
recovers missed wake-ups. The achievement consumer applies accepted solves, completed games, and bug
reports to `user_stats`, then awards every newly satisfied active threshold achievement in the same
transaction. It records each outbox ID in `achievement_event_receipts` with those updates, so retries
are safe. Stats are rebuilt from source records for the affected user, keeping solve and win streaks
correct even if messages arrive out of order. Reference migration also awards thresholds already met
by users in the historical stats backfill. Azure Service Bus delivery is at-least-once; provision both
queues before enabling the relay.

`dev` and `e2e` hold a handful of problems each — enough to exercise every track and both Judge0
paths. Hidden test cases are generated from a reference solution rather than seeded, so the
catalog stays small. The one bulky fixture, the Chinook SQLite database, ships as a binary at
`StackDuel.Data/Assets/chinook-sqlite-db.zip` and is inserted by `seed` rather than carried as a SQL
literal.

#### Running it

```
dotnet run --project StackDuel.Data -- migrate          # schema + reference
dotnet run --project StackDuel.Data -- migrate --dry-run
dotnet run --project StackDuel.Data -- status           # applied/pending per group
dotnet run --project StackDuel.Data -- seed --dev
dotnet run --project StackDuel.Data -- new-script schema AddUserAchievementStats
dotnet run --project StackDuel.Data -- reset --force    # drop every table, then migrate (local only)
dotnet run --project StackDuel.Data -- grant-admin <username>
```

`new-script <group> <name>` creates an empty script in that group's folder using the next
`YYYYMMDDNNNN_Name.sql` filename for today's date. The group must be one of `schema`, `reference`,
`dev`, or `e2e`; run it from the repository root or `StackDuel.Data` directory.

The connection string is taken from `--connection`, else `ConnectionStrings__DefaultConnection`,
else user secrets. The CLI shares the API user-secrets id, so
`dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection>"` covers both.
Add `--groups schema reference` to narrow a run, and `--create-database` to create the database
first if it does not exist. Creating one needs a maintenance database to connect to, so the CLI
tries `postgres`, then `defaultdb` (what Aiven provisions), then `template1`.

#### Adding a script

Drop a `.sql` file into the group's folder named `<yyyyMMddHHmm>_<Name>.sql`. The csproj globs the
folder, so no project edit is needed, and DbUp orders scripts by that name — the timestamp prefix
*is* the ordering, which is also why it avoids the merge conflicts a plain counter causes.

Two rules for the content of a script:

- **Make it idempotent.** Data scripts use literal UUIDs and `ON CONFLICT DO NOTHING` so a partial
  run can be repeated. Schema scripts should be written so re-running them is harmless.
- **Never edit a run-once script that has shipped.** The journal records it as applied, so an edit
  silently diverges environments. Add a new script instead, or move the data to a `Repeatable/`
  script if editing it in place is what you actually want (see below).

#### Data that must be re-applied on every run

A script in a group's root is journaled and runs **once**. A script in that group's `Repeatable/`
subfolder runs on **every** `migrate` or `seed`, is never journaled, and always sorts after the
run-once scripts in its group. Use it for a list the *code* owns and must agree with on every
deploy — statuses, kinds, closed enum-like sets — where editing the list in place is the natural
way to change it:

```
Scripts/Reference/202612010900_OrderStatuses.sql   # run once, journaled
Scripts/Reference/Repeatable/OrderStatuses.sql     # re-applied every run
```

Such a script must be a full upsert, because it runs against a database that already has the
previous version of the list:

```sql
INSERT INTO public.order_statuses (id, key, name, sort_order) VALUES
    ('...-0001', 'pending',  'Pending',  1),
    ('...-0002', 'complete', 'Complete', 2)
ON CONFLICT (key) DO UPDATE
SET name = EXCLUDED.name,
    sort_order = EXCLUDED.sort_order;
```

Two things not to put in `Repeatable/`:

- **Anything an operator can change at runtime.** Feature flags are the trap here: `default_enabled`
  and `rollout_percentage` are edited through the admin API, so a repeatable script would silently
  revert every toggle on each deploy. Operator-owned data belongs in a run-once script that sets the
  initial value and then leaves it alone.
- **Schema changes.** `Schema/Repeatable/` exists for completeness (a view or function definition is
  a reasonable fit), but a table change is a one-time event and belongs in a timestamped script so
  the journal records when it happened.

Removing a row is still a run-once script: a repeatable upsert cannot express a deletion without
also deleting rows that other environments legitimately added.

#### Transactional fixtures for e2e tests

The `e2e` group is where a known starting state for the Playwright suites goes, and those fixtures
almost always belong in `StackDuel.Data/Scripts/E2E/Repeatable/`, since a test run wants the same state every time,
not whatever the last run left behind. Because the script re-runs, delete the rows it owns before
inserting them, scoped to its own fixed ids so it never touches data a test created:

```sql
DELETE FROM public.submissions WHERE id IN ('...-0001', '...-0002');
DELETE FROM public.games       WHERE id = '...-0100';

INSERT INTO public.games (id, ...) VALUES ('...-0100', ...);
INSERT INTO public.submissions (id, game_id, ...) VALUES ('...-0001', '...-0100', ...);
```

Apply them with `seed --e2e`, which the e2e workflow can call after `migrate`. For a genuinely clean
slate instead, `reset --force --e2e` drops every table, migrates, and then applies the fixtures.

Both folders ship empty. Nothing needs them yet: the current reference lists are stable enough that
a new timestamped script is the right way to change them, and the e2e suites create their users
through Auth0 and then call `grant-admin`, which cannot be a script because the user does not exist
until the run is underway.

#### Baselining a database that predates DbUp

A database that already has the schema needs its journal stamped once, or `migrate` will try to
create tables that exist:

```
dotnet run --project StackDuel.Data -- baseline --groups schema
```

`baseline` marks every *pending* script as applied without executing it. Run it once per
environment, before the first DbUp deploy.

### Testing

Two kinds of test project, covering different layers:

- **Unit tests** — `StackDuel.Application.Tests`, `StackDuel.Domain.Tests`
- **Integration tests** — `StackDuel.IntegrationTests`

#### Unit tests

```
dotnet test StackDuel.Application.Tests
dotnet test StackDuel.Domain.Tests
```

#### Integration tests

Requires Docker running — nothing else. `StackDuel.IntegrationTests` spins up a disposable Postgres container via [Testcontainers](https://testcontainers.com/), runs the DbUp schema and reference scripts against it, and tears it down when the run finishes. You don't need `docker-compose up` first, and there's no manual migration or seeding step.

```
dotnet test StackDuel.IntegrationTests
```

Authentication is swapped for a test scheme that trusts an `X-Test-Sub` header instead of a real Auth0 token, so tests can authenticate as any user (created through the real `PUT /api/v1/user` endpoint, or seeded directly for RBAC fixtures like roles/permissions/groups that have no HTTP surface) without minting JWTs. One real external dependency is stubbed out: the RabbitMQ-backed message consumer, which would otherwise try to open a connection to a broker at startup — everything else (Quartz, SignalR, Judge0's HTTP client, Azure Blob storage) starts up as it would in production.

#### Running everything

```
dotnet test StackDuel.slnx
```

runs both unit and integration tests together — Docker must be running for the integration project to pass.

### Feature flags

Feature flags live in `StackDuel.Domain/FeatureFlags` (evaluation logic in `StackDuel.Application/FeatureFlags`), as their own bounded context separate from RBAC. They're operational toggles, not permanent access grants, though group targeting reuses the existing `Group` entity. `dotnet run --project StackDuel.Data -- migrate` creates the seeded `leaderboards` flag; without it, the flag row doesn't exist and resolves as disabled everywhere (evaluation fails closed on an unknown key).

There's no admin UI yet — flags are managed entirely through the API below.

**Check what's resolved for the current caller** (public, no auth — this is what the frontend reads):

```
GET /api/v1/feature-flag
→ { "leaderboards": true }
```

**Admin endpoints** — all require `[RequireUser]` + the `feature-flag:manage:admin` permission (already granted to the seeded `admin` group/role):

| Method | Route                                                       | Body                                         | Does                                             |
| ------ | ----------------------------------------------------------- | -------------------------------------------- | ------------------------------------------------ |
| GET    | `/api/v1/feature-flag/admin`                                | —                                            | List all flags with their overrides              |
| GET    | `/api/v1/feature-flag/admin/{key}`                          | —                                            | Get one flag by key                              |
| POST   | `/api/v1/feature-flag/admin`                                | `{ key, name, description, defaultEnabled }` | Create a new flag                                |
| PUT    | `/api/v1/feature-flag/admin/{id}/default`                   | `{ defaultEnabled }`                         | **Global kill-switch** — on/off for everyone     |
| PUT    | `/api/v1/feature-flag/admin/{id}/rollout`                   | `{ rolloutPercentage }` (0-100)              | **Canary rollout** to a deterministic % of users |
| PUT    | `/api/v1/feature-flag/admin/{id}/user-overrides/{userId}`   | `{ effect: "Allow" \| "Deny" }`              | **Per-user override**                            |
| DELETE | `/api/v1/feature-flag/admin/{id}/user-overrides/{userId}`   | —                                            | Remove a per-user override                       |
| PUT    | `/api/v1/feature-flag/admin/{id}/group-overrides/{groupId}` | `{ effect: "Allow" \| "Deny" }`              | **Per-group override**                           |
| DELETE | `/api/v1/feature-flag/admin/{id}/group-overrides/{groupId}` | —                                            | Remove a per-group override                      |

**Evaluation precedence** (first match wins; `Deny` beats `Allow` within a layer):

1. Explicit user override
2. Explicit group override (find group ids via `GET /api/v1/group`)
3. Percentage rollout bucket — deterministic hash of `flagKey:userId`, so a user stays in/out consistently across requests without storing a per-user assignment. Anonymous callers never participate in rollout.
4. The flag's global default (`defaultEnabled`)

Group targeting reuses the existing RBAC groups. Only `default-user` and `admin` are seeded today — there's no "create group" endpoint yet, so targeting a new cohort (e.g. `beta-testers`) means adding it to `WellKnownAuthorization` and seeding it in `AuthorizationSeeder`, then assigning users to it via `PUT /api/v1/user/{userId}/groups` (which replaces a user's group list, not additive).

**Adding a new flag for a new feature:**

1. Add a key constant to `WellKnownFeatureFlags` (`StackDuel.Domain/FeatureFlags`) and re-export it in `StackDuel.Api/Authorization/WellKnownFeatures.cs`.
2. Create the row via `POST /api/v1/feature-flag/admin`, or add it to `FeatureFlagSeeder` if it should exist automatically after every deploy.
3. Guard the endpoint with `[RequireFeature(WellKnownFeatures.YourFlag)]`.
4. Guard the frontend with `useFeatureFlag(FeatureFlags.YOUR_FLAG)` (`web/src/domains/feature-flags`).

No code changes are needed to flip an existing flag, change its rollout percentage, or add/remove a user or group override — only adding a brand-new flag touches code, and only in the two spots above.

### Language server (Java code intelligence)

Live diagnostics, hover, and completion in the Java editor are powered by a self-hosted [Eclipse JDT Language Server](https://github.com/eclipse-jdtls/eclipse.jdt.ls) (jdtls), bridged to the browser over a raw WebSocket at `/hubs/language-server`. **Currently disabled everywhere** — locally and in production (`LanguageServer:Enabled = false` by default). The feature degrades gracefully when disabled or misconfigured: the Java editor still works, it just has syntax highlighting only, no live diagnostics.

It needs **two separate JDKs**, easy to get backwards:

- **JDK 21+** to run jdtls itself — this build of jdtls refuses to start on JDK 17 (`UnsupportedClassVersionError`).
- **JDK 17** for jdtls to _analyze_ the user's code with — should match whatever JDK Judge0 actually compiles with (`JavaCodeTemplateStrategy` pins `/usr/local/jdk17/bin/javac`), so live diagnostics agree with what happens at submit time.

#### Local setup

1. Download jdtls:

   ```
   ./scripts/download-jdtls.ps1   # or download-jdtls.sh
   ```

   Extracts jdtls into a gitignored `.tools/jdtls/` and prints the config values you need below.

2. Install a JDK 21+ and a JDK 17 locally (any distribution, e.g. [Eclipse Temurin](https://adoptium.net/)).

3. Set user secrets on `StackDuel.Api`:

   ```
   dotnet user-secrets set --project StackDuel.Api LanguageServer:Enabled true
   dotnet user-secrets set --project StackDuel.Api LanguageServer:Java:JdtlsRuntimeJavaHome "<path to JDK 21+>"
   dotnet user-secrets set --project StackDuel.Api LanguageServer:Java:JavaHome "<path to JDK 17>"
   dotnet user-secrets set --project StackDuel.Api LanguageServer:Java:JdtlsLauncherJarPath "<path from step 1>"
   dotnet user-secrets set --project StackDuel.Api LanguageServer:Java:JdtlsConfigDirectory "<path from step 1>"
   ```

4. Restart `StackDuel.Api`. Open the Java editor for any problem — typing something with an undefined symbol should show a live diagnostic without hitting Run.

Other `LanguageServer` options: `MaxConcurrentSessions` (default 10 — each jdtls process is ~200-400MB, size to available memory), `IdleTimeoutMinutes` (default 10 — idle sessions get reaped and their jdtls process killed).

#### Azure App Service (Windows)

App Service deploys are a Kudu zip-deploy of a framework-dependent build (see `scripts/deploy-production.sh`), not a container — there's no package manager to install a JDK with, so the JDKs and jdtls have to be extracted onto the instance's disk directly.

`D:\home` is persistent **and shared across every scaled-out instance** of the plan, so this only needs doing once, not per-instance or per-deploy. `D:\local` is fast local disk but per-instance and ephemeral — that's what `Path.GetTempPath()` already resolves to for per-session jdtls workspaces, which is correct as-is and needs no configuration.

1. Open the Kudu console: `https://<app-name>.scm.azurewebsites.net/DebugConsole` → PowerShell tab.
2. Run:

   ```powershell
   cd D:\home
   New-Item -ItemType Directory -Force -Path tools | Out-Null
   cd tools

   Invoke-WebRequest -Uri "https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jdk/hotspot/normal/eclipse" -OutFile jdk21.zip
   Expand-Archive jdk21.zip -DestinationPath jdk21-raw
   Move-Item (Get-ChildItem jdk21-raw)[0].FullName jdk21
   Remove-Item jdk21.zip, jdk21-raw -Recurse -Force

   Invoke-WebRequest -Uri "https://api.adoptium.net/v3/binary/latest/17/ga/windows/x64/jdk/hotspot/normal/eclipse" -OutFile jdk17.zip
   Expand-Archive jdk17.zip -DestinationPath jdk17-raw
   Move-Item (Get-ChildItem jdk17-raw)[0].FullName jdk17
   Remove-Item jdk17.zip, jdk17-raw -Recurse -Force

   New-Item -ItemType Directory -Force -Path jdtls | Out-Null
   Invoke-WebRequest -Uri "https://download.eclipse.org/jdtls/snapshots/jdt-language-server-latest.tar.gz" -OutFile jdtls.tar.gz
   tar -xzf jdtls.tar.gz -C jdtls
   Remove-Item jdtls.tar.gz

   (Get-ChildItem "jdtls\plugins\org.eclipse.equinox.launcher_*.jar")[0].FullName
   ```

   The last line prints the launcher jar path (filename has a version suffix that changes per jdtls release).

3. Set these as **Application settings** (Portal → App Service → Configuration), not user secrets — Azure uses `__` instead of `:` for nested keys:

   | Name                                         | Value                            |
   | -------------------------------------------- | -------------------------------- |
   | `LanguageServer__Enabled`                    | `true`                           |
   | `LanguageServer__Java__JdtlsRuntimeJavaHome` | `D:\home\tools\jdk21`            |
   | `LanguageServer__Java__JavaHome`             | `D:\home\tools\jdk17`            |
   | `LanguageServer__Java__JdtlsConfigDirectory` | `D:\home\tools\jdtls\config_win` |
   | `LanguageServer__Java__JdtlsLauncherJarPath` | (path printed in step 2)         |

4. **Enable WebSockets** on the App Service (Configuration → General settings → Web sockets) — off by default, and unlike the SignalR hubs this endpoint has no long-polling fallback if it's off.
5. Restart the App Service.

Known limitation: a restart, deploy, or scale event kills every active jdtls process along with the rest of the sandbox — sessions just die and reconnect on next use (degrades gracefully, no crash), there's no cross-restart session persistence.

### Deployment environments

The deployment workflows use GitHub Environments named `Scrum` and `Production`.
Each environment should define the same settings, with values appropriate for that target.

Environment variables:

- `APP_URL`: Public URL for the deployed API. Used for the GitHub deployment environment link.
- `AZURE_WEBAPP_NAME`: Name of the Azure App Service to deploy to.
- `CORS_ALLOWED_ORIGINS`: Comma-separated list of allowed frontend origins.
- `DEPLOY_SCRIPT_PATH`: Repo-relative path to the deployment script to execute, for example `scripts/deploy-scrum.sh`.
- `MESSAGEBUS_TRANSPORT`: `RabbitMQ` or `AzureServiceBus`.
- `MESSAGEBUS__AZURESERVICEBUS__FULLYQUALIFIEDNAMESPACE`: Service Bus namespace used with the App Service managed identity.
- `QUARTZ_SUBMISSIONCLEANUPJOB_CRONEXPRESSION`: Cron expression for the submission cleanup job.
- `QUARTZ_OUTBOXMESSAGEPUBLISHERJOB_CRONEXPRESSION`: Backstop schedule for publishing outbox events; defaults to every 30 seconds.

Environment secrets:

- `AUTH0_AUDIENCE`: Auth0 API audience.
- `AUTH0_DOMAIN`: Auth0 domain.
- `AZURE_SERVICEBUS_CONNECTION_STRING`: Optional local/development fallback when using Azure Service Bus; Azure deployments should use the namespace setting and managed identity instead.
- `AZURE_WEBAPP_PUBLISH_PROFILE`: Publish profile XML for the Azure App Service (same content used by the `azure/webapps-deploy` action), used to authenticate the Kudu zip deploy.
- `DB_CONNECTION_STRING`: Database connection string used by the Data CLI and the app runtime.
- `RABBITMQ_HOST`: Required when `MESSAGEBUS_TRANSPORT` is `RabbitMQ`.
- `RABBITMQ_PASSWORD`: Required when `MESSAGEBUS_TRANSPORT` is `RabbitMQ`.
- `RABBITMQ_USERNAME`: Required when `MESSAGEBUS_TRANSPORT` is `RabbitMQ`.
- `RABBITMQ_VIRTUALHOST`: Required when `MESSAGEBUS_TRANSPORT` is `RabbitMQ`.
- `APPLICATIONINSIGHTS_CONNECTION_STRING`: Optional, but recommended for production telemetry.

The deploy workflows publish the API, generate an EF migrations bundle, run the migrations against `DB_CONNECTION_STRING`, and then execute `DEPLOY_SCRIPT_PATH`.
The deployment script receives the following environment variables:

- `APP_URL`
- `ASPNETCORE_ENVIRONMENT`
- `AUTH0_AUDIENCE`
- `AUTH0_DOMAIN`
- `AZURE_SERVICEBUS_CONNECTION_STRING`
- `MESSAGEBUS__AZURESERVICEBUS__FULLYQUALIFIEDNAMESPACE`
- `AZURE_WEBAPP_NAME`
- `AZURE_WEBAPP_PUBLISH_PROFILE`
- `CORS_ALLOWED_ORIGINS`
- `DB_CONNECTION_STRING`
- `MESSAGEBUS_TRANSPORT`
- `MIGRATION_BUNDLE_PATH`
- `PUBLISH_DIR`
- `QUARTZ_SUBMISSIONCLEANUPJOB_CRONEXPRESSION`
- `QUARTZ_OUTBOXMESSAGEPUBLISHERJOB_CRONEXPRESSION`
- `RABBITMQ_HOST`
- `RABBITMQ_PASSWORD`
- `RABBITMQ_USERNAME`
- `RABBITMQ_VIRTUALHOST`
- `APPLICATIONINSIGHTS_CONNECTION_STRING`

### Code generation

Scaffolding for new controllers, services, commands, queries, repositories, domain entities, and
value objects is available via `dotnet new` templates. See [`CODE_GENERATION.md`](CODE_GENERATION.md).

### Project structure

| Project                       | Description                                |
| ----------------------------- | ------------------------------------------ |
| `StackDuel.Api`               | HTTP API                                   |
| `StackDuel.Application`       | Application logic and handlers             |
| `StackDuel.Domain`            | Domain models                              |
| `StackDuel.Infrastructure`    | EF Core, repositories, persistence         |
| `StackDuel.Application.Tests` | Unit tests — handlers, mocked repositories |
| `StackDuel.Domain.Tests`      | Unit tests — domain models                 |
| `StackDuel.IntegrationTests`  | Integration tests — real API + Postgres    |
| `Data`                        | DbUp CLI for migrations and seeding        |
