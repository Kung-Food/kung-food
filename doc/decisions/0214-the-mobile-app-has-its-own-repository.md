# 0214: The mobile app has its own repository

Date: 2026-12-27. Area: mobile, platform. Status: accepted.

## Context

The app ([ADR 0202](0202-a-flutter-app-beside-the-web-app.md)) was a folder here for one slice. It shares no code with the server, needs none of its tools, has a licence permission the rest does not, and is released by stores rather than with the server. It had its own CI jobs and build targets already ([ADR 0204](0204-mobile-checks-apart-from-the-rest.md)).

## Decision

1. **The app is in `Kung-Food/mobile`**, with the history of `src/mobile`, its plan, its epics and its own checks, which need no .NET.
2. **Server work for the app stays here**, with an issue and a pull request in this repository.
3. **The app keeps copies of the files it needs from here**: the API document, `theme.css` and the Kitchen's golden fixtures. Each copy is pinned to one server release, and a check there fails when it differs from that release.
4. **Decisions about the app stay in this folder**, so there is one list of them.

This replaces 0204, and points 1 and 6 of 0202 where they name `src/mobile`.

## Costs accepted

1. A server change that breaks the app shows up when the app moves to a newer release, not in the pull request that made it. The API level and the check for breaking changes in the app's plan are what guard a released app.
2. A feature that needs both is two pull requests, the server's first.

## Not chosen

1. **Reading the files from this repository's `main`.** The app's checks would fail for changes nobody made there.
2. **A git submodule.** It brings the whole repository for three files.
