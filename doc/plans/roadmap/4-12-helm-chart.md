# Helm chart

Phase 4, item 12. A Helm chart for Kubernetes.

## Built

- `deploy/helm/kung-food`, with Postgres from the pgvector chart or the reader's own, versitygw or another blob store, and an optional Ingress ([ADR 0191](../../decisions/0191-a-helm-chart-checked-on-every-change.md), issue 591).
- The chart's defaults start with no values given, checked by `./build.ps1 Test-Chart` and the Chart CI job ([ADR 0191](../../decisions/0191-a-helm-chart-checked-on-every-change.md)).
- A page in the Self-hosting group of the docs site ([ADR 0191](../../decisions/0191-a-helm-chart-checked-on-every-change.md)).
- `./build.ps1 Publish-Chart`, which the Release workflow runs after the images, pushes the chart to ghcr.io with the image tag as its version ([ADR 0193](../../decisions/0193-the-chart-is-published-with-the-images.md), issue 595).
- `./build.ps1 Publish-Release`, with which a Release run from `main` ends, creates a GitHub release that names the images, the chart and the merged pull requests ([ADR 0201](../../decisions/0201-a-github-release-for-each-release-run.md), issue 608).

## Not built

- Signing the chart.
- An Artifact Hub listing.
- A Gateway API route.
- A NetworkPolicy.
- Scheduled backups.
- More than one API replica.

## Not checked

- A run on a real cluster with a domain and TLS.
