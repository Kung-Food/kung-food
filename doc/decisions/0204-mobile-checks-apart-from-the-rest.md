# 0204: The mobile app is checked apart from the rest

Date: 2026-12-26. Area: mobile, platform. Status: superseded by [0214](0214-the-mobile-app-has-its-own-repository.md). Built by issue 618.

## Context

`src/mobile` ([ADR 0202](0202-a-flutter-app-beside-the-web-app.md)) needs Flutter, a JDK and, for iPhone, a Mac with Xcode. Nothing else in the repository needs any of them.

## Decision

1. **The app has its own build targets and CI jobs.** The targets are not in `Default` or `All`, so work on the server or web app needs no Flutter.
2. **A change only to `src/mobile` runs no .NET or web job**, and a change elsewhere runs no mobile job, except to `ci.yml` and `.github/actions`, which run them all ([ADR 0112](0112-ci-runs-what-a-pull-request-can-affect.md)).
3. **A file outside `src/mobile` joins the `mobile` filter when the app reads it** (`openapi.json`, `theme.css`, the kitchen fixtures), not before. The later slice that reads it adds it.
4. **FVM is pinned by version and SHA-256** in a composite action, `.github/actions/setup-fvm`.
5. **CI builds release, not debug**, since that is what a store gets.
6. **The lowest versions are iOS 17 and Android 10.**
7. **Nothing of Flutter or Gradle is cached yet.**

## Costs accepted

1. A change to a shared file that breaks the app shows up only once the filter names that file.
2. A macOS job.
