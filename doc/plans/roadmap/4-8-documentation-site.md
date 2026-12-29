# Documentation site

Phase 4, item 8. [Epic 398](https://github.com/Kung-Food/kung-food/issues/398), [plan 10](../10-docs-site.md). A landing page and docs at `doc/site`, built with Docusaurus and deployed to Firebase Hosting by its own workflow.

## Built

- The site with an Introduction page, and the targets `Docs-Install`, `Docs-Build` and `Docs-Serve` ([ADR 0111](../../decisions/0111-documentation-site.md), issue 399).
- `docs.yml`, with a preview for each pull request and a live deploy from `main` ([ADR 0111](../../decisions/0111-documentation-site.md)).
- The docs site's landing page: the promise, the recipe page screenshot, why it exists, four principles and a three-step self-hosting teaser ([issue 402](https://github.com/Kung-Food/kung-food/issues/402)).
- The docs site's landing page has six features, each with a screenshot from `doc/screenshots`, the dark and phone versions where they exist ([issue 402](https://github.com/Kung-Food/kung-food/issues/402)).
- The Introduction, Architecture (with a Mermaid diagram in the site's palette), Contributing and Testing pages ([issue 407](https://github.com/Kung-Food/kung-food/issues/407)).
- A root `CONTRIBUTING.md` that points to Contributing ([issue 407](https://github.com/Kung-Food/kung-food/issues/407)).
- The configuration reference, generated from the settings classes and the AppHost's parameters by `./build.ps1 Generate-Config` and checked by `ConfigurationDocument` ([ADR 0117](../../decisions/0117-configuration-reference-generated-from-settings-classes.md), issue 414).
- Every key once read by name moved into a settings class ([ADR 0117](../../decisions/0117-configuration-reference-generated-from-settings-classes.md)).
- A Configuration page on how settings are read, with two worked examples ([ADR 0117](../../decisions/0117-configuration-reference-generated-from-settings-classes.md)).
- `deploy/compose.yaml`: Postgres with pgvector, versitygw as the blob store, a bucket job, the migrator, the API on loopback ([ADR 0118](../../decisions/0118-a-compose-file-checked-on-every-change.md), issue 420).
- `deploy/.env.example` and an optional `api.env` for the compose file, which is started with images of the commit and checked by `./build.ps1 Test-Compose` and the Compose CI job ([ADR 0118](../../decisions/0118-a-compose-file-checked-on-every-change.md)).
- A Self-hosting group that Run it yourself opens: overview, Run it with Docker Compose, Put it behind HTTPS, Backups and upgrades, The parts one by one ([ADR 0118](../../decisions/0118-a-compose-file-checked-on-every-change.md)).
- A Connect Claude or ChatGPT page listing the MCP tools ([ADR 0118](../../decisions/0118-a-compose-file-checked-on-every-change.md)).
- An API reference at `/api`, rendered by Scalar from `src/web/openapi.json` on every build and republished when the golden file changes ([ADR 0121](../../decisions/0121-api-reference-serves-scalar-and-the-document-itself.md), issue 423).
- The API reference has an intro on the base URL and the session cookie, is for reading only, and is in the site's palette and theme ([ADR 0121](../../decisions/0121-api-reference-serves-scalar-and-the-document-itself.md)).
- The custom domain `kungfood.dev`, which the canonical links name; `kung-food-d68bb.web.app` serves the same site without a redirect ([issue 425](https://github.com/Kung-Food/kung-food/issues/425)).
- Lossless WebP copies of the screenshots, each published once, and Scalar's bundle loaded from jsDelivr at a pinned version ([ADR 0146](../../decisions/0146-docs-site-screenshots-are-webp-built-into-the-pages.md), [ADR 0147](../../decisions/0147-api-reference-loads-scalar-from-jsdelivr.md)).
- The WebP copies and the pinned Scalar bundle make a docs build about a third of its old size ([ADR 0146](../../decisions/0146-docs-site-screenshots-are-webp-built-into-the-pages.md), [ADR 0147](../../decisions/0147-api-reference-loads-scalar-from-jsdelivr.md)).
- An Install the app page: installing the PWA, its updates, sharing to it, the import bookmarklet and what works offline.
- The Install the app page also covers the device features: camera, barcode scan, wake lock, timer alerts, calendar subscription.
- A separate landing page for kungfood.io at `doc/landing`, plain HTML with a Log in button to app.kungfood.io, deployed by `landing.yml` ([ADR 0197](../../decisions/0197-landing-page-is-plain-html.md)).

## Not built

- ARM images.
- An Open Graph image.
- `www.kungfood.dev`.
- A table of the settings the libraries read themselves.
- Hosted accounts, which the kungfood.io page says are coming later.

## Not checked

- A run of the guide on a real server with a domain and TLS.
- Google sign-in behind a proxy.
- A tried restore from the backup commands.
- A real Claude, Claude Code or ChatGPT connection.
