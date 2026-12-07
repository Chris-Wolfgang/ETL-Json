# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

### Changed

### Deprecated

### Removed

### Fixed

### Security


## [0.12.0] - 2026-12-07

### Added

- Add a `net11.0` build of the package (the existing targets are unchanged). (#579)

### Fixed

- `JsonLineExtractor` resumed from `StartByteOffset` no longer drops a U+FEFF character at the resume offset, which left every later `CurrentByteOffset` of the run 3 bytes short; that line is now read as content, as in a fresh run. (#682)

### Internal

- `PackageValidationBaselineVersion` advances to 0.11.0 now that the package is on the NuGet CDN, so the next release validates its API surface against what actually shipped. (#644)
- Mark the buffer-pool and buffer-compaction mutants in `ByteBufferWriter` and `JsonArrayElementReader` as equivalent, and add tests that kill three surviving `JsonArrayElementReader` mutants. (#441)
- Mark the `ConfigureAwait(false)` arguments in the extractors, loaders and array-element reader as equivalent mutants for Stryker; no behaviour change. (#441)
- The single- and multi-stream extractors drop a private options helper that only null-checked; each constructor keeps the same `ArgumentNullException` for a missing `options`. (#441)
- Mark the offset-clamping, probe and null-path mutants in `JsonLineExtractor` as equivalent, and add tests that pin how it detects encodings and orders its argument checks. (#441)
- The `EtlPipeline` JSON source and sink extensions pass `options` straight to the stage constructor instead of branching on null; no behaviour change. (#441)
- Remove a redundant empty `default` section from the array-element reader's step loop (InspectCode RedundantEmptySwitchSection). (#639)
- Mark the cleanup, null-path and error-path mutants in `JsonSingleStreamExtractor` and `LazyFileStream` as equivalent, drop an always-zero error count from the malformed-element item number, and pin which argument the path constructors name when several are null. (#441)
- Mark the dry-run, pooled-buffer and dispose mutants in `JsonSingleStreamLoader` as equivalent, and test that the array is written to the stream once the buffer reaches the flush threshold. (#441)

## [0.11.0] - 2026-11-23

### Added

- Path-based `JsonLineExtractor` and `JsonSingleStreamExtractor` constructors no longer leak the file handle when the options record is null, open the file for asynchronous I/O, and gain `(string path, JsonTypeInfo<T> typeInfo, ...)` overloads for source-generated, trim-safe use. (#593)

### Fixed

- The named-source `JsonMultiStreamExtractor` and named-destination `JsonMultiStreamLoader` constructors that serialize by reflection (no `JsonTypeInfo<T>`) now carry `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` like the other reflection-based constructors, so a trimmed or native-AOT app gets the IL2026/IL3050 warning at the call site instead of a silent runtime failure. (#501)
- The extractors and loaders no longer reach reflection-based `System.Text.Json` from their worker code: a stage built with a `JsonTypeInfo<T>` is now fully trim- and native-AOT-safe (the AOT smoke publish reports 0 IL2026/IL3050, down from 6 + 6), and the remaining `JsonNamedStream` / `JsonNamedDestination` constructors of `JsonMultiStreamExtractor` and `JsonMultiStreamLoader` that serialize by reflection now carry `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` like every other reflection-based constructor. Consumers that call those constructors from trimmed or AOT-analysed code with warnings-as-errors will now see IL2026/IL3050 at the call site; no public member was removed or changed in signature, so binary and source compatibility are otherwise unchanged. (#538)
- `JsonMultiStreamExtractor` rejects a `JsonNamedStream` carrying a null stream with an `InvalidOperationException` naming the source (was a `NullReferenceException`); `JsonSingleStreamExtractor` logs a Warning when a skip or dead-letter policy ends the run early at a malformed element instead of logging normal completion; `JsonLineLoader` flushes the stream before completing. (#524)
- The path-based fluent sink terminators now create or truncate the output file when the run starts writing, not when the pipeline is built. (#598)
- `JsonLineExtractor` checkpoint offsets (`CurrentByteOffset`) now count the byte-order mark, use the encoding detected from it, and detect CRLF line endings past the first 256 bytes, so resuming from `StartByteOffset` no longer starts mid-line on BOM-prefixed, UTF-16/UTF-32 or long-line CRLF files. (#522)
- `JsonLineExtractor.CurrentByteOffset` is now an absolute stream position for a stream the caller already advanced, and never passes the end of the stream for a final line without a terminator. (#595)
- The JSON loaders now apply `ErrorPolicy` to a record that fails to serialize: Skip drops it, counts it in `CurrentErrorItemCount` and leaves no partial output; the default aborts with the original exception. (#599)
- `MaximumItemCount` is now checked before the next record, source or upstream item is consumed, so the item after the limit can no longer fail the run or be pulled from upstream. (#594)
- `JsonMultiStreamExtractor` now throws `InvalidOperationException` naming the index when a supplied `JsonNamedStream` entry is null, instead of a `NullReferenceException`. (#619)
- `JsonSingleStreamExtractor` now reads and deserializes one array element at a time, so an element past `MaximumItemCount` is never parsed and a malformed element no longer fails the run before the items ahead of it are delivered. (#584)
- `JsonSingleStreamLoader` now writes to the destination only through `WriteAsync`, batched, so it works on streams that forbid synchronous I/O and no longer issues one blocking write per record. (#597)
- `JsonSingleStreamLoader` now honours `WriteIndented`, `IndentCharacter`, `IndentSize`, `NewLine`, `Encoder` and `MaxDepth` from the serializer options or `JsonTypeInfo`, matching the other loaders; previously its output was always compact with default escaping. (#523)

### Documentation

- Corrected the blank-line log level in the `JsonLineExtractor` remarks and the `FlushAsync` cancellation token on older target frameworks in `JsonMultiStreamLoader`. (#592)
- Documented that `JsonLineLoader` never writes a byte-order mark, so a non-UTF-8 file must be read with the same `Encoding` on `JsonLineExtractorOptions`. (#596)

### Internal

- Updated `Wolfgang.Etl.Abstractions`, `Wolfgang.Etl.TestKit`, `Wolfgang.Etl.TestKit.Xunit` and `Wolfgang.Etl.ErrorPolicies` to 0.27.0. (#602)
- Updated `Wolfgang.Etl.Abstractions`, `Wolfgang.Etl.TestKit`, `Wolfgang.Etl.TestKit.Xunit` and `Wolfgang.Etl.ErrorPolicies` to 0.28.0. (#608)
- `PackageValidationBaselineVersion` advances to 0.10.0 now that the package is on the NuGet CDN, so the next release validates its API surface against what actually shipped. (#437)
- Added TestKit `IdempotentLoaderContractTests` (typed progress, new in 0.28.0) for the three loaders: a second run on the same instance processes every item and reports only its own count. (#609)
- Project-file cleanup: drop properties the library project duplicated from `Directory.Build.props` and the executable-only `ApplicationIcon`; no API change. (#529)
- `RecordTypeInfo<TRecord>` now defines its trim/AOT warning text only on the target frameworks whose `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` attributes use it, which clears the two InspectCode unused-member findings on the older frameworks; no behaviour or public surface changes. (#576)
- Remove two unused log-message delegates, an unused cached `JsonSerializerOptions`, and inert `CA1031` suppressions; no behaviour change. (#521)
- The OpenSSF Scorecard workflow's top-level `permissions:` is `read-all` again (Scorecard's documented setting, kept in step with repo-template), which supersedes the 0.8.1 entry about replacing it with `contents: read`; each job still grants only the write scopes it needs. (#539)

## [0.10.0] - 2026-09-22

### Added

- Built against `Wolfgang.Etl.Abstractions` 0.25.0 (and TestKit / TestKit.Xunit 0.25.0): the base-stage `ReportingInterval` / `MaximumItemCount` / `SkipItemCount` setters are deprecated fleet-wide in favour of the options record, and `IncrementCurrentItemCount(int)` / `IncrementCurrentSkippedItemCount(int)` are available to derived stages. (#387)

### Fixed

- `JsonSingleStreamLoader` disposes its `Utf8JsonWriter` with `ConfigureAwait(false)`: the `await using` form captured the caller's synchronization context, a deadlock path for sync-over-async hosts on `net462` / `netstandard2.0`.
- Packages ship one `THIRD-PARTY-NOTICES.md` - the per-package file generated from each project's own NuGet closure - instead of failing to pack (`NU5118`) because the repository-wide file was still added alongside it. (#416)
- Ship `net5.0`, `net6.0` and `net7.0` assemblies: the `netstandard2.0` build, loaded beside the `net5.0`+ `Wolfgang.Etl.Abstractions` asset, would throw `MissingMethodException` on any write to an inherited options-record property (`IsExternalInit` modreq mismatch). Each runtime now gets an assembly compiled against its matching Abstractions asset. (#327)

### Documentation

- `THIRD-PARTY-NOTICES.md` added at the repo root (shipped runtime dependencies with version and licence) and packed into the NuGet package. (#298) (#389)

### Internal

- Built against Wolfgang.Etl.Abstractions / ErrorPolicies / TestKit / TestKit.Xunit 0.26.0 (trim- and native-AOT-compatible on net8.0+; no API change from 0.25.0), so the package now requires Abstractions 0.26.0 or later. (#417)
- New `src/.editorconfig`: S1133 (scheduled `[Obsolete]` setters, #325) and S3427 (optional-parameter overlaps with the single-argument constructors that #295 retires) are off for the src project until the 2026-12-15 removal wave, with dated notes. (#404)
- Src clean-up: `RejectSerializerOptions` declares the null it already tolerates (`Options?`), the three loaders' `IsDryRun` get a real summary (not inherited), and the two extractors' guard-only `ApplyOptions` become static. (#405)
- Redundant `using`s removed from five options records and three loader test files; `ConstructorOverloadResolutionTests` marks its explicit trailing `null` arguments as deliberate. (#406)
- The options constructor assigns the stage's backing fields directly instead of going through the deprecated setters, so the `CS0618` suppressions that covered those writes are gone. None of the four stages' deprecated setters validate, so no record-side guard was needed. (#384) (#389)
- Record the compiler-synthesized members of the shipped records in `PublicAPI.Shipped.txt` (per-TFM files for the covariant `<Clone>$` lines); they were public all along, no surface change. (#329)

## [0.9.0] - 2026-09-16

### Changed

- **`new X(source, options: null)` — a `null` passed by name — no longer compiles (`CS0121`)** on any stage: the new
  record overloads name their parameter `options` too, deliberately. Every other existing spelling still binds the
  serializer-options overload (`new X(source)`, `new X(source, null)`, a typed null); drop the name or type the null.
  See the migration guide.
- `Wolfgang.Etl.Abstractions` / `.ErrorPolicies` 0.23.4 → 0.24.0 (`.TestKit` / `.TestKit.Xunit` for the test project).
  The three dry-run contract tests use the now non-generic TestKit base.
- The ten `(source, JsonSerializerOptions?, ILogger?)` constructors are hidden from IntelliSense and retained permanently,
  superseded by the record constructors (`(source, options, logger)`, with `SerializerOptions` on the record); same rule and reasoning as
  the single-argument constructors below. Nothing changes for callers.
- The eight single-argument constructors — `(Stream)` on the four single-stream stages, `(IEnumerable<Stream>)` /
  `(IEnumerable<JsonNamedStream>)` on `JsonMultiStreamExtractor<T>` and the two factory forms on
  `JsonMultiStreamLoader<T>` — are hidden from IntelliSense (`[EditorBrowsable(Never)]`) and retained permanently
  for binary compatibility, the rule the fleet applies to constructors superseded by an optional-parameter
  overload (Chris-Wolfgang/ETL-Abstractions#461, Chris-Wolfgang/ETL-Csv#284). Not `[Obsolete]`: `new X(source)`
  binds to them by exact match, so a warning could only be silenced with a redundant `logger: null`. Nothing
  changes for callers.
- **`logger` is now an optional trailing constructor parameter across all six extractor / loader
  types.** The eight `(source, ILogger<T> logger)` constructors on `JsonLineExtractor<T>`,
  `JsonLineLoader<T>`, `JsonSingleStreamExtractor<T>`, `JsonSingleStreamLoader<T>`,
  `JsonMultiStreamExtractor<T>` (stream and named-source forms) and `JsonMultiStreamLoader<T>`
  (stream-factory and named-destination forms) now declare `ILogger<T>? logger = null`. Passing
  `null` — or omitting it — resolves to `NullLogger.Instance` instead of throwing
  `ArgumentNullException`.

  Not a breaking change: each parameter list is unchanged, so the emitted signatures are identical
  and PackageValidation against the published baseline passes. Only the nullability annotation and
  the default were added.

  This aligns ETL-Json with the fleet-wide convention — logger always last, always optional —
  already followed by `Etl-DbClient`. The `JsonTypeInfo<TRecord>` overloads are unchanged; they
  remain a separate AOT-safe family.

### Added

- README section *Configuring a stage* and `docs/migrations/v0.8-to-v0.9.md` covering the records, the
  `serializerOptions` rename, the deprecated setters and the hidden constructors.
- **Options records for all six stages** (ADR-0009, first half of #303; Chris-Wolfgang/ETL-Abstractions#455):
  `JsonLineExtractorOptions`, `JsonSingleStreamExtractorOptions`, `JsonMultiStreamExtractorOptions` (inheriting
  `ExtractorOptions`) and `JsonLineLoaderOptions`, `JsonSingleStreamLoaderOptions`, `JsonMultiStreamLoaderOptions`
  (inheriting `LoaderOptions`) from Wolfgang.Etl.Abstractions 0.24. Each carries the stage's own settings
  (`Encoding`, `EnableCheckpointing`, `StartByteOffset` on the line extractor; `Encoding` and `IsDryRun` on the
  line loader; `IsDryRun` on the other loaders) plus the inherited `ReportingInterval`, `MaximumItemCount`,
  `SkipItemCount` and `ErrorPolicy`, all `{ get; init; }`, plus `SerializerOptions` for the reflection-based serializer.
  The source-generated path keeps `JsonTypeInfo<TRecord>` as a constructor parameter (the type info carries its own
  serializer options); a record that sets `SerializerOptions` is rejected by those constructors.
- **Constructors taking the record**, one per input shape and serializer family, with the record as a required
  parameter directly after the source (`(source, options, logger = null)` and `(source, typeInfo, options, logger = null)`;
  the file-path forms likewise). Required rather than defaulted so
  every existing call keeps binding to the constructor it binds to today. The existing constructors are unchanged;
  the `{ get; set; }` properties are unchanged in this release and deprecated in the next.

### Deprecated

- The seven configuration setters — `Encoding`, `EnableCheckpointing`, `StartByteOffset` on `JsonLineExtractor<T>`;
  `Encoding` and `IsDryRun` on `JsonLineLoader<T>`; `IsDryRun` on `JsonSingleStreamLoader<T>` and
  `JsonMultiStreamLoader<T>` — are `[Obsolete]` on the **setter accessor** (reads stay warning-free), pointing at the
  options record to use instead (second half of #303). Nothing is removed; removal follows in a later release.

### Removed

- `JsonLineLoader<TRecord>`, `JsonSingleStreamLoader<TRecord>` and `JsonMultiStreamLoader<TRecord>` no longer implement
  `ISupportDryRun`; Wolfgang.Etl.Abstractions 0.24 removes the interface (Chris-Wolfgang/ETL-Abstractions#457).
  `IsDryRun` itself is unchanged on the loaders and now also configurable through their options records.

## [0.8.1] - 2026-08-22

Patch release. **Zero source or public-API changes** — consumers of `Wolfgang.Etl.Json`
0.8.1 receive byte-identical assemblies to 0.8.0. The delta is entirely maintainer-facing
code-scanning hygiene.

### Security

- **Scorecard SARIF layer suppression.** `.github/workflows/scorecard.yaml` now filters
  `results.sarif` before upload, dropping five whole rules (`DangerousWorkflowID`,
  `BranchProtectionID`, `CodeReviewID`, `CIIBestPracticesID`, `FuzzingID`) and the
  `nugetCommand` / `pipCommand` sub-checks of `PinnedDependenciesID` that are structurally
  won't-fix on this repo. `gitHubAction` pin regressions still fire — the filter is scoped to
  structurally-not-actionable findings. Applies the pattern from
  Chris-Wolfgang/Extensions-Logging-Data#188; brings open Scorecard alerts from 23 down to
  1 (SASTID, kept as real signal). Refs #267.
- **zizmor `dangerous-triggers` waiver.** New `.github/zizmor.yml` waives
  `dangerous-triggers` on `pr.yaml`, where `pull_request_target` is intentional (see the
  `pr.yaml` SECURITY NOTE header — workflow YAML runs from trusted `main`, PR head is scan
  input only). Auto-discovered by zizmor 1.5.2 per the fleet standard. Also updated
  `workflow-security.yaml`'s path trigger from the ignored root `.zizmor.yml` to the
  discovered `.github/zizmor.yml` so edits actually re-run zizmor.

## [0.8.0] - 2026-08-17

Minor release. Two consumer-visible changes: (1) `JsonSerializerOptions` is now optional on every
public stream/source constructor so a logger can be supplied without also building an
`JsonSerializerOptions`; (2) the ETL core dependency floor moves to `Wolfgang.Etl.Abstractions`
0.23.2. The rest of the release is repo hygiene — code-scanning cleanup that killed the ~600-alert
InspectCode flood tracked in #267, plus workflow-security hardening.

### Added

- Optional `options` parameter on the public `(stream / source, JsonSerializerOptions, ILogger?)`
  constructors of every extractor and loader. `null` now means "use the `System.Text.Json`
  serializer default" (matches the framework's own `JsonSerializer.Serialize<T>` /
  `Deserialize<T>` convention). Consumers can now write, for example,
  `new JsonSingleStreamLoader<Person>(stream, logger: myLogger)` instead of
  `new JsonSingleStreamLoader<Person>(stream, new JsonSerializerOptions(), myLogger)`.
  The stored `_options` field was already nullable and every downstream `JsonSerializer.*` call
  site already handled it, so no other behaviour changes. Closes #266.

### Changed

- Adopted **ETL core 0.23.2** — `Wolfgang.Etl.Abstractions` / `.TestKit` / `.TestKit.Xunit` /
  `.ErrorPolicies` all bumped 0.22.0 -> 0.23.2. The Abstractions 0.23.2 dependency floor
  (`Microsoft.Bcl.AsyncInterfaces >= 10.0.5`) is already satisfied by the existing 10.0.10 pins,
  so no transitive cascade.
- Hoisted per-`TRecord`-instantiation constants (`_operationTag`, `_componentTag`,
  `_newLineUtf8`, `DefaultOptions`) from every generic `Json*Extractor` / `Json*Loader<T>` up to
  non-generic `JsonMetrics`. The CLR now allocates each constant once instead of duplicating it
  per closed generic type. Internal refactor; no consumer-visible change.

### Fixed

- **Fleet-wide fix — `PublicApiAnalyzer` false-positive flood.** `Directory.Build.props` now
  gates the `Microsoft.CodeAnalysis.PublicApiAnalyzers` `PackageReference` on
  `Exists('PublicAPI.Shipped.txt')`. Without this gate the analyzer loaded in every project
  (src, tests, benchmarks, examples) and emitted `RS0016` / `RS0037` / `RS0036` for every public
  member in projects without PublicAPI tracking, producing ~524 false-positive alerts. Zero
  behaviour change for src/ projects that already track PublicAPI. Closes #267.
- **`PublicAPI.Shipped.txt` catch-up.** Fourteen members that shipped in 0.7.0 but were never
  tracked (record `init` setters + `override ToString` / `EqualityContract` on
  `JsonNamedStream` / `JsonNamedDestination` / `JsonReport`, the `string!`-path constructors on
  `JsonSingleStreamExtractor` / `JsonLineExtractor`, and the checkpointing surface on
  `JsonLineExtractor`) plus nullability annotations on 40 pre-existing entries. Also closes #254.

### Security

- `aot-smoke.yaml` migrated from `pull_request_target` to `pull_request` (safer default for a
  workflow that only builds and runs example code). Added a top-level `permissions: contents: read`
  block.
- `pr-benchmarks.yaml` moved its `pull-requests: write` grant from workflow-level down to the
  single job that needs it, and now sinks `github.event.pull_request.*.sha` into env vars before
  `git checkout` to eliminate the template-injection surface.
- `codeql.yaml`'s "Complete Security Scan" step sinks four `steps.*.outcome` template expansions
  into a step-level `env:` block.
- `scorecard.yaml` replaced `permissions: read-all` with the explicit `permissions: contents: read`.
- Hash-pinned `pip install zizmor==1.5.2` in `workflow-security.yaml` via a new
  `.github/workflows/zizmor-requirements.txt` listing every 1.5.2 wheel + sdist SHA-256 from PyPI.

Not addressed in this release (intentional / deferred): the `pull_request_target` trigger on
`pr.yaml` (deliberate — see its 15-line security-note; carries the protected-file guard for
`.editorconfig` / `Directory.Build.props` / `BannedSymbols.txt` / workflow files), the
`dotnet restore` `PinnedDependenciesID` alerts (needs a fleet-wide `packages.lock.json` +
`--locked-mode` initiative), and the `contents: write` grants on `benchmarks` / `docfx` / `release`
(legitimate — required to publish to `gh-pages` and upload release assets).

## [0.7.0] - 2026-08-13

### Changed

- Adopted **ETL core 0.22.0** — `Wolfgang.Etl.Abstractions` 0.21.0 -> 0.22.0, along with the
  test-only `Wolfgang.Etl.TestKit` / `Wolfgang.Etl.TestKit.Xunit` references. 0.22.0 is the release in
  which the TestKit packages were folded into the ETL-Abstractions repository and now build and ship
  from there. The public API of all four core packages is unchanged.
- Inherited from Abstractions 0.22.0: the `await foreach` sites in `ExtractorBase` and
  `TransformerBase` now use `ConfigureAwait(false)`, removing a sync-over-async deadlock risk for
  consumers on the `net462` and `netstandard2.0` targets that drive the pipeline from a
  synchronization context. No behavioural change on the modern targets.

## [0.6.0] - 2026-08-10

Minor release (pre-1.0 breaking): adopts the per-item error-handling model from
`Wolfgang.Etl.Abstractions` 0.21+ and retires the parallel local error surface, so a failed record is
handled and counted consistently with every other stage in a pipeline. Validates against the 0.5.0
baseline with the intentional removals waived in `CompatibilitySuppressions.xml`.

### Added

- The extractors now inherit the base **`ErrorPolicy`** property (from `Wolfgang.Etl.Abstractions`
  0.21+): assign a `Func<ItemErrorContext, ItemErrorAction>` to skip, log, and/or dead-letter records
  that fail to deserialize. Ready-made policies live in the new **`Wolfgang.Etl.ErrorPolicies`** package
  (`ItemErrorPolicy.Skip` / `Abort` / `SkipAndLog(logger)` / `SkipAndDeadLetter(...)` /
  `SkipDeadLetterAndLog(..., logger)`, the dead-letter factories overloaded for an
  `ICollection<ItemErrorContext>` or a `System.Threading.Channels.ChannelWriter<ItemErrorContext>`).
  Unset is fail-fast; failed records flow through the base `HandleItemError` and are counted by
  `CurrentErrorItemCount`, so a skip surfaces in the pipeline's aggregate like every other stage.

### Changed

- **Breaking:** upgraded to `Wolfgang.Etl.Abstractions` 0.21.0 (the base `ErrorPolicy` +
  `Wolfgang.Etl.ErrorPolicies` 0.21.0) and `Wolfgang.Etl.TestKit` 0.14.0.

### Removed

- **Breaking:** the local `ErrorHandling` enum, the `Errors` collection on each extractor, and the
  `JsonDeserializationError` type — a parallel error mechanism that did not report through the
  pipeline. Replaced by the inherited base `ErrorPolicy` hook + the shared `ItemErrorPolicy` factory
  (capture the raw content and exception via a dead-letter policy). Breaking is acceptable pre-1.0; the
  base names keep one vocabulary across the ETL family.

## [0.5.0] - 2026-07-22

### Added

- Fluent `EtlPipeline` JSON factories, composing on the generic pipeline in
  `Wolfgang.Etl.Abstractions` 0.16.0 so JSON reads/writes flow through cross-format pipelines —
  `EtlPipeline.Create().JsonLineExtractor<Person>("in.jsonl").JsonLineLoader<Person>("out.jsonl").RunAsync()`.
  Source factories `JsonLineExtractor<T>` / `JsonSingleStreamExtractor<T>` (extension methods on
  `EtlPipeline`) and sink terminators `JsonLineLoader<T>` / `JsonSingleStreamLoader<T>` (extension
  methods on `IEtlPipeline<T>`), each with path, `Stream`, and optional `JsonSerializerOptions`
  overloads. Path-based factories own the file stream they open and dispose it when the run
  completes; stream-based overloads leave the stream's lifetime to the caller. Closes #62.
- Path-based constructors on `JsonLineExtractor<TRecord>` and `JsonSingleStreamExtractor<TRecord>`
  (`(string path, JsonSerializerOptions? = null, ILogger? = null)`) that open and own the file,
  closing it when extraction completes or the extractor is disposed.
- Checkpoint/resume support on `JsonLineExtractor<TRecord>`: new `EnableCheckpointing` (settable,
  default `false`), `StartByteOffset` (settable) and `CurrentByteOffset` (read-only) properties. Set
  `EnableCheckpointing` to `true`, then capture `CurrentByteOffset` after each yielded item to record
  a byte-position checkpoint; set `StartByteOffset` on a fresh extractor to resume from that position.
  Byte tracking is opt-in because it adds per-line overhead on the extraction hot path — with
  `EnableCheckpointing` left `false` (the default) there is no cost, and reading `CurrentByteOffset`
  throws `InvalidOperationException`. Resuming via `StartByteOffset` does not itself require the flag.
  The stream must be seekable when `StartByteOffset` is greater than zero. Line endings (`\n` vs
  `\r\n`) are detected automatically. Closes #16.
- Built-in OpenTelemetry metrics via `System.Diagnostics.Metrics`. All extractors and loaders emit
  counters (`wolfgang.etl.json.items.extracted`, `.items.loaded`, `.items.skipped`) and an operation
  duration histogram (`wolfgang.etl.json.operation.duration`) under the `Wolfgang.Etl.Json` meter,
  tagged with `etl.operation`, `etl.component`, and `etl.record_type`. Closes #14.

### Changed

- Bumped the `Wolfgang.Etl.Abstractions` dependency from 0.15.0 to 0.16.0, required by the fluent
  `EtlPipeline` JSON factories.

## [0.4.0] - 2026-07-15

### Changed

- `JsonLineLoader<TRecord>` now writes directly to the output stream instead of wrapping it in a
  `StreamWriter`, avoiding an unnecessary buffering layer.

### Fixed

- Suppressed the UTF-8 byte-order mark (BOM) emitted by `JsonLineLoader<TRecord>` on older target
  frameworks so JSONL output is byte-identical across all TFMs.

## [0.3.0] - 2026-07-13

### Added

- `JsonLineExtractor<TRecord>.Encoding` and `JsonLineLoader<TRecord>.Encoding` settable properties
  (`System.Text.Encoding?`) that control the character encoding used when reading or writing the
  JSONL stream. When `null` (the default), existing behavior is preserved: the extractor infers
  encoding from the stream's BOM (falling back to UTF-8) and the loader writes UTF-8. Closes #12.
- `ISupportDryRun` implemented on `JsonLineLoader<TRecord>`, `JsonSingleStreamLoader<TRecord>`,
  and `JsonMultiStreamLoader<TRecord>`. When `IsDryRun` is `true`, the loader runs the full
  pipeline (enumeration, `SkipItemCount`/`MaximumItemCount`, progress counters, logging) but
  skips all writes to output stream(s). `JsonMultiStreamLoader` additionally skips calling the
  stream factory. Closes #178.
- `JsonNamedStream` record: pairs a `Stream` with an optional name for use with `JsonMultiStreamExtractor`.
- `JsonNamedDestination` record: pairs a `Stream` with an optional name for use with `JsonMultiStreamLoader`.
- `JsonMultiStreamExtractor<TRecord>` now accepts `IEnumerable<JsonNamedStream>` sources; the current source name surfaces in `JsonReport.CurrentSourceName` during progress reporting.
- `JsonMultiStreamLoader<TRecord>` now accepts `Func<TRecord, JsonNamedDestination>` factory; the current destination name surfaces in `JsonReport.CurrentSourceName` during progress reporting.
- `JsonReport.CurrentSourceName` property: the name of the stream currently being processed (`null` when not supplied or for non-multi-stream operations).
- `JsonReport(int, int, string?)` constructor overload exposing `currentSourceName`.

### Performance

- On the `ErrorHandling.Throw` path in `JsonLineExtractor` and `JsonMultiStreamExtractor`,
  the `JsonDeserializationError` object is no longer allocated before re-throwing the original
  `JsonException` (the object was constructed but never used on that path).

## [0.2.2] - 2026-07-06

### Changed

- Dependabot bump: dotnet-dependencies group (7 packages).

## [0.2.1] - 2026-06-26

> Library public API is unchanged from `0.2.0`. This release is canonical
> CI/docs/metadata work plus a binding-stability fix and an async-context fix.

### Added

- `Microsoft.CodeAnalysis.PublicApiAnalyzers` with a `PublicAPI.Shipped.txt`
  baseline for breaking-change detection.
- Canonical NuGet package metadata: SourceLink, deterministic CI builds, and
  `.snupkg` symbol packages.
- CodeQL `security-extended` query pack, and benchmark and mutation-testing
  (Stryker) workflows.

### Changed

- SHA-pinned all GitHub-owned Actions to commit hashes (least-privilege
  `permissions:` blocks already in place).
- Consolidated `<Nullable>` and analyzer package references into
  `Directory.Build.props`.
- Documentation site now uses an inline meta-refresh root page plus the in-page
  version picker.

### Fixed

- Pinned `<AssemblyVersion>` to `1.0.0.0` (with prerelease-safe `<FileVersion>`)
  for .NET Framework binding stability.
- `scripts/build-pr.ps1` now pipes the gitleaks tarball to `tar -xz -f -` to
  avoid a silent CI hang on GNU tar's default `/dev/tape`.
- `JsonSingleStreamExtractor` now suppresses the synchronization context on its
  `await foreach` (`ConfigureAwait(false)`), avoiding a potential deadlock for
  consumers on the `net462` / `netstandard2.0` targets.

### Removed

- Post-setup bootstrap files that were one-time template carry-overs.

## [0.2.0] - 2026-04-27

### Changed

- `ILogger<T>` is now optional rather than required on all extractors and loaders.
- Bumped to `0.2.0` and upgraded the `Wolfgang.Etl.Abstractions` dependency.

### Fixed

- Made the `JsonSerializerOptions` constructor parameter nullable and fixed a
  progress-timer race condition.

## [0.1.0] - 2026-03-24

### Added

- Initial release of `Wolfgang.Etl.Json`: `JsonSingleStreamExtractor` /
  `JsonSingleStreamLoader`, `JsonMultiStreamExtractor` / `JsonMultiStreamLoader`,
  and `JsonLineExtractor` / `JsonLineLoader`, built on
  `Wolfgang.Etl.Abstractions`.
- `JsonTypeInfo<TRecord>` constructors for source-generated, AOT-friendly
  serialization.

### Performance

- Cached the default `JsonSerializerOptions` and log operation-name strings as
  static fields; sealed the extractor and loader classes.

[Unreleased]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.12.0...HEAD
[0.12.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.8.1...v0.9.0
[0.8.1]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.2.2...v0.3.0
[0.2.2]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/Chris-Wolfgang/ETL-Json/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/Chris-Wolfgang/ETL-Json/releases/tag/v0.1.0
