# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```
dotnet build                                                   # build the solution (FeaturewiseProto.sln)
dotnet test                                                    # run all tests
dotnet test --filter "FullyQualifiedName~RegisteringAFeatureTwiceThrows"   # run one test
```

`global.json` pins the .NET 10 SDK (released versions only, rolls forward to the latest feature band). Tests use xUnit 2.

A change is done when the build is warning-free (doc comments included) and the full test run passes. For a behaviour change, temporarily remove the new code to confirm its test fails.

## What this is

Featurewise is a library (`Featurewise/` and `Featurewise.Hosting/`) for structuring a service as a set of **features** (queries, commands and workers) invoked through **links** (records that name a feature and carry its arguments). `README.md` is the user-facing explanation of the model and its rules; read it before changing behaviour. The XML doc comments in the library are the detailed spec of each API's behaviour and are kept in step with the code (`GenerateDocumentationFile` is on, so a public member without one produces a build warning).

The design rules the code enforces, which changes must preserve (README "Boundaries"):
- **Features don't invoke features.** A feature that leads to another returns a link to it; shared logic goes in a service.
- **Every link names one feature.** Links derive from `Link<TFeature, TResult>` and nothing else.
- **Deny by default.** A feature with no authorization rule can't be invoked.
- **Links outlive the code that made them.** Adding a nullable or defaulted argument is safe; removing, renaming or requiring one takes two releases.

Settled decisions, not to be reopened: named authorization policies were rejected; `Invocation` deliberately holds neither the args nor the result; idempotency belongs to features (the framework only passes the key along); versioning has no machinery, only the compatible-change habit; `Feature.Invoke` always takes a cancellation token; Native AOT isn't supported.

## Conventions

- One type per file, except generic arities of one name, which share a file (`Link.cs`, `IFeature.cs`).
- Feature names: commands are verb phrases, queries are noun phrases, workers are `Handle` plus what triggers them. In the tests, `EmployeeSearch` is a query, `Remind` a command and `HandleEmployeeLeft` a worker.
- Prose (README, XML docs) is in classic style: direct, no metadiscourse, no hedging.

## Architecture

`Featurewise/` (the `Featurewise.Core` package) holds what a service's core is written with: `Feature`, `Query`, `Command`, `Worker`, `IFeature`, the `Link` hierarchy, `Invocation`, `LinkPermissions`, `InvokeRequirement`, `SystemCaller`, the `Any*Caller` rules, `FeatureNameAttribute`, `LandingAttribute`, `EmitsLinksToAttribute` with its `Channel`, `TriggeredByAttribute` with its `Trigger`, and `Nil`. The last three attributes only describe a service for its readers, such as a diagram; `RegisterFeature` rejects `[Landing]` on anything but a query, and `[TriggeredBy]` on anything but a worker. `Featurewise.Hosting/` holds what entrypoints use: `Features`, `FeaturesBuilder`, `FeatureRegistry`, `AddFeatures` and `InvocationDeniedException`. Core must not depend on Hosting, so a core that references only `Featurewise.Core` can't invoke features. Hosting creates `Invocation` and `LinkPermissions` through Core's internals (`InternalsVisibleTo`); doc comments in Core name Hosting's types with `<c>`, since a `cref` can't reach them.

- **`Link` hierarchy** (`Link.cs`): `Link` → `Link<TResult>` → `Link<TFeature, TResult>`, with `private protected` constructors so every link must derive from the last and therefore names exactly one feature. A feature's `Args` record is its link. `CausedBy` is stamped from `Activity.Current` at construction, excluded from equality, and cleared on deserialization unless the JSON supplied it.
- **`Feature<TArgs, TResult>`** (`Feature.cs`) implements the non-generic `IFeature` so `Features` can invoke any feature from a plain `Link`. Its constructor is `private protected`, so features derive from one of chapter 1's three families instead: `Query` (changes nothing, safe to repeat), `Command` (changes state, someone may be waiting) or `Worker<TArgs>` (nobody waits, result fixed as `Nil`; it logs its own outcome). `Features.FamilyOf(name)` exposes the family to entrypoints, and `Features.IsQuery(name)` asks it about queries, from the registry, so links-only registrations count. A feature's `TArgs` must be a link to the feature itself (`Link<TheFeature, TResult>`); the compiler can't enforce that, so `FeaturesBuilder.RegisterFeature` checks it by reflection.
- **`Features`** (`Features.cs`) is the single invocation pipeline, in two modes sharing the same `Invoke`:
  - *Standalone*: `new Features(service)` owns a `FeaturesBuilder` and a lazily built `ServiceProvider` (`ValidateScopes`/`ValidateOnBuild`). `Build()` or the first `Invoke` builds it and closes registration.
  - *Hosted*: `services.AddFeatures(service, ...)` (`FeatureServiceCollectionExtensions.cs`) registers into the host's container; `Features` is constructed internally with the host's provider.
- **`FeaturesBuilder`** registers shared infrastructure once per service collection (logging, authorization core, scoped `Invocation` and `LinkPermissions`, and a singleton `FeatureRegistry`) and finds an existing registry on later calls. Features are registered as **keyed scoped services under `Features.FeatureKey`**, a private object, which is how "features can't depend on features" is enforced: nothing else can resolve them, so a dependent fails container validation.
- **`Invoke` pipeline order** matters: reject nested invocation (an `AsyncLocal<bool>`) → check registration → create async scope → start `Activity` (parent = current activity; `CausedBy` becomes an `ActivityLink`) → populate scoped `Invocation` → log scopes and start message → authorize via `LinkPermissions.MayInvoke` *before* resolving the feature → invoke → log outcome (the result's runtime type name, i.e. the case). Authorization failures that throw are logged as failures; a denial is logged as a warning and throws `InvocationDeniedException`. Caller cancellation is logged as cancellation, not failure.
- **Authorization** is deny-by-default through ASP.NET Core authorization: `InvokeRequirement` with the link as the resource. `RegisterFeature<TFeature, TRule1[, TRule2[, TRule3]]>` registers a feature with one to three rules (authorization handlers), checked by reflection to handle the feature's `Args`; there is no other way to register a handler. A feature's own rule is nested in it (`Fire.Rule`); `AnyCaller`, `AnySignedInCaller` and `AnySystemCaller` are ready-made. `[AllowAnonymous]` is not honoured, and a feature that has it is rejected at registration. `SystemCaller.For(name)` makes a named, authenticated principal for jobs.
- **Service id**: every `Features` belongs to one service (`Features.Service`, e.g. `hr`, no `/`), given at construction; repeated `AddFeatures` calls must agree. It qualifies the feature name a link's JSON carries (`hr/Fire`), so a link with no service or another one is refused with `JsonException`.
- **JSON** (`FeatureRegistry.ConfigureJson`): adds `LinkJsonConverterFactory`, which writes every link with its feature named in a property that says the family, `$query`, `$command` or `$worker` (`Features.FeatureProperty`), as `<service>/<feature name>` (the name from the class name or `[FeatureName]`), then its arguments as a plain object. Reading accepts the property anywhere, refuses one that doesn't match the feature's family or names two, and still reads the older `$feature`, which is never written. (A converter, not System.Text.Json polymorphism, because polymorphism has one discriminator name per base type.) It also adds type-info modifiers that enforce required/non-null link arguments on read (links only, so host types are unaffected), and make registered result types with cases, and types with cases that they hold, polymorphic with a `$case` discriminator (unless the type's own `[JsonPolymorphic]` or `[JsonDerivedType]` says otherwise). Cases are public non-abstract types nested in an abstract result type; they should stay unsealed.
- `Features` registers its own `ActivityListener` so every invocation gets an activity id even without OpenTelemetry.

## Package

The library ships as two NuGet packages, `Featurewise.Core` and `Featurewise.Hosting` (both in the namespace `Featurewise`), always together at one version, published to nuget.org by CI with trusted publishing (a policy on the owner's nuget.org account, `ada1974m`, trusts this repository's `ci.yml`, so no key is stored; the workflow's `NuGet/login` step swaps its OIDC token for a short-lived key). `Directory.Build.props` holds their shared metadata and version: `0.1.0-preview.<run>` from CI and `0.1.0-dev` from a local `dotnet pack FeaturewiseProto.sln -c Release`. Each project file holds its package's id and description. Because Hosting uses Core's internals, its package depends on exactly its own version of Core, which a target in `Featurewise.Hosting.csproj` arranges. `.github/workflows/ci.yml` builds warning-free and tests on every pull request and push; each push to main also packs and publishes both as a preview. Services pin a version, such as the sample in the sibling `sample` repo (`../sample`), so a change one of them needs here means publishing a preview and bumping its pin; `sample` can also build against a local checkout of this repo.

## Tests

The tests are split by topic into `*Tests.cs` files (`RegistrationTests`, `InvocationTests`, `AuthorizationTests`, `JsonTests`, `HostingTests`, …), named as sentences describing behaviour. Test classes run one at a time (`TestParallelization.cs`), because a test's `ActivityListener` hears every invocation in the process. The other files in that project are small purpose-built features, authorization handlers and helpers that the tests exercise (e.g. `Fire`, `EmployeeReview`, `Promote` as a deliberately mis-declared feature, `Callers` for test principals, `CapturingLoggerProvider` for asserting on logs). Add a new fixture feature as its own file with a one-line comment saying what it's for.
