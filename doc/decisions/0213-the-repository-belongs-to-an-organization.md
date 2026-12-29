# 0213: The repository and its images belong to the Kung-Food organization

Date: 2026-12-27. Area: platform. Status: accepted.

## Context

The repository, its images and its project board were under the owner's personal account. The mobile app is to have a repository of its own, and one owner should hold both. GitHub moves a repository's issues, pull requests, releases and secrets to a new owner, but not its container packages, nor a project board that belongs to a person.

## Decision

1. **The repository is `Kung-Food/kung-food`.** GitHub redirects the old address for as long as nothing new is made there, so nothing is ever created at `chrisdrobison/kung-food`.
2. **Images and the chart are published to `ghcr.io/kung-food`.** The release workflow takes the name from the repository's owner. The compose file, the chart's values and the guide name it in full.
3. **The old packages stay, unchanged.** `ghcr.io/chrisdrobison/...` keeps every version up to `2026.12.27.6`, so an existing install can still pull its tag. They get no new versions, and old versions are not copied to the new address.
4. **The board is project 1 of the organization**, rebuilt with each item's status and phase. It covers every repository of the organization. The old board is kept as a backup and not updated.

## Costs accepted

1. A self-hoster changes the image or chart address once, at their next upgrade. Pulling a newer tag from the old address fails; the [upgrade guide](../site/docs/self-hosting/backups-and-upgrades.md) says what to change.
2. Issues, pull requests and older decisions still name the old address.
