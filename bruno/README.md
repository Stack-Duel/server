# StackDuel API collection (Bruno)

A [Bruno](https://www.usebruno.com/) collection covering every endpoint `StackDuel.Api`
exposes, with Auth0 sign-in wired up so you get a real access token by signing in through
the Auth0 login page.

```
bruno/
├── bruno.json            collection manifest
├── collection.bru        Auth0 OAuth2 config, shared headers, collection docs
├── environments/         local, scrum, production
├── .env                  tenant and environment values (gitignored)
├── .env.example          what .env needs
└── <folder>/             one folder per API area, with folder.bru + requests
```

## Getting started

1. Install Bruno: `winget install Bruno.Bruno`, or download it from
   [usebruno.com/downloads](https://www.usebruno.com/downloads).
2. Copy `.env.example` to `.env` and fill it in. The local Auth0 values are already in the
   `.env` on your machine except `AUTH0_CLIENT_SECRET`, which you can copy from `web/.env`.
3. Open Bruno, **Open Collection**, and pick this `bruno` folder.
4. Pick the **local** environment in the top right.
5. Run the API: `dotnet run --project StackDuel.Api` (it listens on `http://localhost:5041`).
6. Send **Auth / Sign In and Fetch Token**.

## How the Auth0 sign-in works

The collection authenticates with OAuth 2.0 authorization code + PKCE, configured on the
collection so every request inherits it. The credentials are cached under the id
`stackduel`.

The first request you send opens Auth0's Universal Login page in a window. You sign in
there, Bruno exchanges the code for a token, and from then on it attaches
`Authorization: Bearer <token>` to every request and refreshes the token when it expires.

Two details make this work against a .NET API rather than just returning a userinfo token:

- **`audience`** is sent as an extra parameter on the authorization request (the Auth tab's
  Additional Parameters, persisted in `collection.bru`). It has to match the API's
  `Auth0:Audience`, otherwise Auth0 returns an opaque token and the API answers `401`.
- **`offline_access`** in the scope is what gets a refresh token, so you are not pushed
  back to the login page every hour. The Auth0 API needs "Allow Offline Access" switched on.

### The three Auth requests

| Request | What it is for |
| --- | --- |
| **Sign In and Fetch Token** | Starts the flow, asserts the API accepts the token, and copies the raw token into the global variable `accessToken` so you can paste it into curl or Scalar. |
| **Force Re-Sign In** | Clears the cached credential first, so Auth0 asks you to sign in again. Use it to switch accounts or pick up changed permissions. |
| **Show Token Claims** | Decodes the cached token and logs its header, claims, and the permissions and flags the API resolved. First stop for a `401` or `403`. |

### Which Auth0 application to point at

`.env` currently points at the same dev application the web app uses, because its callback
URL (`http://localhost:3000/account/callback`) is already allowed, so the flow works with
no Auth0 dashboard changes. That application is a Regular Web App, which is why
`AUTH0_CLIENT_SECRET` is needed.

The cleaner setup, when you want to stop sharing the web app's credentials: create a
**Native** application in Auth0 named something like `StackDuel API Client (Bruno)`, add
`http://localhost:3000/callback` to its Allowed Callback URLs, authorize it for the
StackDuel API with "Allow Offline Access" on, then set `AUTH0_CLIENT_ID` and
`AUTH0_CALLBACK_URL` to match and leave `AUTH0_CLIENT_SECRET` blank. Native applications
authenticate with PKCE alone, so no secret ends up on anyone's disk.

Nothing has to listen on the callback URL. Bruno intercepts the redirect in its own window;
Auth0 only checks that the URL is on the allow list.

## Conventions

- URLs are `{{baseUrl}}/api/v{{apiVersion}}/...`, so an API version bump is one variable.
- Path segments use `:name` placeholders bound in each request's **Path** tab, reading
  environment variables like `{{problemId}}`.
- Optional query parameters ship **disabled**. Tick them in the Query tab to send them.
- Requests that create something store the new id into an environment variable
  (`gameId`, `problemId`, `submissionId`, `campaignId`, …) in a post-response script, so the
  rest of the folder works without copy-paste.
- Every request has a `docs` block saying what it does and which permission or feature flag
  it needs. Folders have one too.
- Enum values are sent as strings, because the API registers `JsonStringEnumConverter`.
- Pagination is 1-based: `page=1&size=20&timestamp={{$isoTimestamp}}`.

## Filling in the ids

The environments declare the ids the requests need as disabled, empty variables. On a fresh
database, run these first and copy ids out of the responses:

| Variable | Where it comes from |
| --- | --- |
| `languageId`, `languageVersionId` | **Reference Data / Get Languages** |
| `gameModeKey`, `trackKey` | **Games / Get Game Modes**, **Games / Get Tracks** |
| `problemId`, `problemSlug` | **Problems / Get Problems** |
| `problemSetupId` | **Problems / Get Problem Setup** |
| `groupId` | **Reference Data / Get Groups** |
| `userId`, `username` | **Users / Get Admin Users** |

Admin requests need the matching RBAC permission, so sign in as a user whose groups grant
it. The `campaigns` and `leaderboards` folders also sit behind feature flags: check
**Feature Flags / Get My Flags** if those endpoints return `404`.

## Running from the CLI

```bash
npm install                       # from this folder, installs @usebruno/cli
npm run smoke                     # read-only requests against a running local API
npx bru run --env local -r        # the whole collection, recursively
npx bru run Users --env local -r  # one folder
```

`npm run smoke` runs the requests tagged `smoke`: read-only endpoints that need no seeded
ids, which makes it a quick check that an API is up and that auth works.

CLI runs cannot open a browser, so the authorization code flow does not work headlessly.
For a scripted run, get a token with Auth0's client credentials grant against a
machine-to-machine application and pass it in, for example
`npx bru run --env local -r --env-var accessToken=$TOKEN`, with a collection-level header
of `Authorization: Bearer {{accessToken}}`. That is also the shape a CI job would take.

## Keeping the collection current

`server/.claude/skills/` carries the Bruno agent skills, so Claude Code can extend this
collection the same way it was built: ask it to add the requests for a new controller and
it will follow `bruno-collection-generator` and `bruno-test-writer`.
