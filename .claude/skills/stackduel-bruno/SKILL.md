---
name: stackduel-bruno
description: Conventions for the Bruno collection at server/bruno, which covers every StackDuel.Api endpoint and signs in through Auth0. Use when adding, editing, or debugging requests in that collection, when a controller gains or loses an endpoint, or when someone asks how to get an API token for manual testing.
metadata:
  type: workflow
when_to_use: "adding a request to the Bruno collection, a new or changed API controller, .bru files, server/bruno, getting an Auth0 access token for the API, 401 or 403 against the local API"
---

# StackDuel Bruno collection

`server/bruno` is a Bruno collection covering every endpoint in `StackDuel.Api`, one folder
per controller area. `server/bruno/README.md` is the human-facing guide; this file is the
rule set to follow when changing the collection.

Two upstream skills cover the general craft: `bruno-collection-generator` for structure and
`bruno-test-writer` for assertions. The rules below are what is specific to this API, and
they win where they differ.

## Keep it in sync with the controllers

When a controller under `StackDuel.Api/Controllers/` gains, loses, or changes an endpoint,
update the matching folder in the same change. The mapping is one folder per controller
area, with `Reference Data` holding the small lookup controllers (`LanguageController`,
`GroupController`, `RequiredProblemLanguageController`) and `Webhooks` holding the anonymous
Judge0 callback.

Read the controller and its `Requests/` record to get the real shape. Do not infer a body
from the endpoint name.

## Rules

- **Format is `.bru`**, not OpenCollection YAML. The whole collection is `.bru`; do not mix.
- **URLs** are always `{{baseUrl}}/api/v{{apiVersion}}/...`. Never hardcode a host or `v1`.
- **Path parameters** use `:name` in the URL plus a `params:path` block binding each one to
  an environment variable. Add the variable to all three environment files, disabled and
  empty, when it is new.
- **Optional query parameters** ship disabled (`~name: ` in `params:query`) and are left out
  of the URL query string. Required ones are enabled and present in both.
- **Pagination** is 1-based, and the pageable endpoints bind `page`, `size`, and a
  `timestamp` that should use Bruno's `{{$isoTimestamp}}`.
- **Enums** are sent as strings: the API registers `JsonStringEnumConverter`. Spell them
  exactly as the C# enum members, and list the valid values in the request's `docs`.
- **Auth** is `auth: inherit` on every request, so the collection's Auth0 config applies.
  The only exception is the Judge0 callback, which is `[AllowAnonymous]` and uses
  `auth: none`.
- **Docs are required.** Every request gets a `docs` block saying what it does and naming
  the RBAC permission (from `WellKnownAuthorization`) or feature flag
  (`WellKnownFeatures`) it needs. Every folder gets one too.
- **Chaining**: a request that creates something stores the new id into the environment
  variable the rest of the folder reads, in a `script:post-response` guarded on the status
  code. Do not chain further than that.
- **Tests** go on read-only requests that need no seeded data, and those get `tags: [smoke]`
  so `bru run --tags smoke` stays a usable health check. Requests that need ids or write
  data get docs instead of tests, so the smoke run does not depend on database state.
- **No secrets in committed files.** Tenant and environment values live in
  `server/bruno/.env` (gitignored) and reach the collection through
  `{{process.env.NAME}}`, referenced from the environment files. If you add one, add it to
  `.env.example` too.

## Auth0 sign-in

Collection-level OAuth 2.0 authorization code + PKCE, credentials id `stackduel`. The
`audience` parameter in the `auth:oauth2:additional_params:auth_req:queryparams` block is
what makes Auth0 issue a JWT for this API instead of an opaque token; without it every
request gets a `401`. It has to match the API's `Auth0:Audience`.

The `Auth` folder has the three requests worth knowing: **Sign In and Fetch Token** starts
the browser flow and copies the token into the global variable `accessToken`, **Force
Re-Sign In** clears the cached credential so Auth0 shows the login page again, and **Show
Token Claims** decodes the token when something returns `401` or `403`.

Debugging order for an auth failure: check the token's `aud` and `exp` with **Show Token
Claims**, then the caller's resolved permissions in the same response, then whether the
endpoint sits behind a feature flag.

## Verifying a change

Bruno's own parser is the check that a `.bru` file is well formed. There is no npm install
in this folder by default, so from a scratch directory:

```bash
npm install @usebruno/lang
node -e "const l=require('@usebruno/lang'),fs=require('fs');l.bruToJsonV2(fs.readFileSync(process.argv[1],'utf8'))" <file>.bru
```

`collectionBruToJson` is the entry point for `collection.bru` and `folder.bru`;
`bruToEnvJsonV2` for the environment files. Note that the published `@usebruno/lang` lags
the desktop app, so it may reject newer blocks (the OAuth2 `additional_params` ones, for
example) that the app itself accepts.

To actually send requests, the API has to be running (`dotnet run --project StackDuel.Api`,
`http://localhost:5041`) along with Postgres, RabbitMQ, and Azurite from
`docker-compose.yml`.

## The upstream helper scripts need Python

The three upstream skills ship optional Python helpers under their own `scripts/`
directories (`scaffold_opencollection.py`, `generate_tests.py`,
`render_github_action.py`, `latest_version.py`). They are installed here verbatim, but
Python is not on PATH on this machine, so they will not run as-is. Write the files
directly instead; the scripts are only a deterministic shortcut, not a dependency.

Note that `scaffold_opencollection.py` emits OpenCollection YAML, which is not this
collection's format. Use it as a reference, not as a generator for `server/bruno`.
