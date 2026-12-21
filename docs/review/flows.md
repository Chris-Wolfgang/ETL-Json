# Review flow map — ETL-Json

The thorough code review (`claude-sessions/standards/code-review.md`) uses this map. A **file pass** reads every file. A **flow pass** traces each flow below end to end, through every file it crosses, and checks the invariants listed against it. When a reviewer finds a flow that is missing, they add it here in the ledger PR.

The library builds on ETL-Abstractions (`ExtractorBase`, `LoaderBase`, `EtlPipeline`), so invariants I1–I4 are the ETL-Abstractions ones applied to this repo's workers; I5–I10 are specific to JSON, JSON Lines and `System.Text.Json`.

## Areas

A file belongs to the first area whose pattern it matches.

| # | Area | Paths | Files | Lines (approx.) |
|---|---|---|---|---|
| 1 | src-examples-docs | `src/`, `examples/`, `benchmarks/`, `docs/`, `docfx_project/`, `changelog/`, `assets/`, root `*.md`, `LICENSE` | 109 | 11.1k |
| 2 | tests | `tests/` (unit, integration, doc-example compilation, SourceLink) | 65 | 13.8k |
| 3 | ci-build | `.github/`, `scripts/`, `.githooks/`, `.config/`, and the root build and config files (`Directory.Build.*`, `.editorconfig`, `.globalconfig`, `BannedSymbols.txt`, `compat-suppressions.txt`, `global.json`, `*.slnx`, `*.slnx.DotSettings`, `coverlet.runsettings`, `.gitleaks*`, `.gitattributes`, `.gitignore`, `.template-version`) | 73 | 15.8k |

## Invariants

| Id | Name | Meaning |
|---|---|---|
| I1 | count-exact | `IncrementCurrentItemCount` / `IncrementCurrentSkippedItemCount` run exactly once per record. `SkipItemCount` and `MaximumItemCount` are honoured exactly (0, `int.MaxValue`, beyond the input), across stream boundaries in the multi-stream types; loaders stop pulling upstream once the maximum is reached (`ItemLimit`), so no item past the limit is produced, counted or failed on. |
| I2 | cancel | A cancelled token stops the work promptly and surfaces as `OperationCanceledException`; no stream is read or written after the call returns. |
| I3 | progress | `JsonReport` values are monotonic (including `CurrentSourceName` for named sources), the final report reflects the true end state on success, failure and cancellation, and one progress-timer tick produces exactly one report. |
| I4 | cleanup-ownership | Path constructors and the pipeline extensions open and own their file (`FileStreams`, `LazyFileStream`) and close it on completion and on `Dispose`; `Stream` constructors never dispose the caller's stream. Multi-stream types dispose each stream they reach, on success, error and early break. |
| I5 | element-delivery | A top-level array is streamed element by element: every good element before a malformed one is delivered first (`JsonArrayElementReader` fast path on seekable streams, rewind and element-at-a-time fallback, element-at-a-time on non-seekable streams), a non-array root or trailing content is rejected, and nothing past the returned element is parsed. |
| I6 | json-lines | `JsonLineExtractor` treats each line as one record (blank lines, CRLF/LF, final line without a newline handled as documented), honours `Encoding` with BOM detection falling back to UTF-8, and with `EnableCheckpointing` reports a `CurrentByteOffset` that resumes without skipping or repeating a record; reading `CurrentByteOffset` without checkpointing throws. `JsonLineLoader` writes exactly one line per record with the chosen `Encoding`. |
| I7 | output-shape | `JsonSingleStreamLoader` writes one well-formed array (empty source → `[]`); the multi-stream loader writes one document per `JsonNamedDestination`; `ByteBufferWriter` and the async write path lose or duplicate no bytes; `IsDryRun` writes nothing but counts the same. Loader output extracts back to the same records (round-trip). |
| I8 | error-policy | A deserialization or serialization failure goes through the options' `ErrorPolicy` once: `Abort` rethrows the original `JsonException`, `Skip` counts and continues. |
| I9 | aot-trim | Workers call only the `JsonTypeInfo<T>` overloads of `JsonSerializer` through `RecordTypeInfo`; the only reflection path is `RecordTypeInfo.FromOptions`, and every public constructor or extension that reaches it carries `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`. The `JsonTypeInfo` overloads work under Native AOT (AOT smoke example). |
| I10 | api-tfm | Every public-surface change is tracked in the PublicAPI files (shared, `legacy`, `modern`), compatible with the package-validation baseline and `compat-suppressions.txt`; constructor overloads kept for binary compatibility still bind as documented. Behaviour, including culture-independent output, is the same on every target framework (net462 … net11.0, netstandard2.0). |
| I11 | fail-closed | A CI or release gate that cannot evaluate fails instead of passing; coverage, mutation, benchmark, API-compatibility and doc-example checks read real results. |

## Flows

| Id | Flow | Path | Invariants |
|---|---|---|---|
| F1 | Extract a JSON array | `JsonSingleStreamExtractor<TRecord>` ctors (`Stream`, path, `JsonSerializerOptions` or `JsonTypeInfo<TRecord>`, options record) → `ExtractWorkerAsync` → `JsonArrayElementReader.ReadAsync` → skip/max → `IncrementCurrentItemCount` → caller enumeration | I1 I2 I4 I5 I8 I9 |
| F2 | Extract JSON Lines | `JsonLineExtractor<TRecord>` ctors (`Stream`, path, `Encoding`, `EnableCheckpointing`) → `ExtractWorkerAsync` → line split and BOM handling → deserialize per line → `CurrentByteOffset` | I1 I2 I4 I6 I8 |
| F3 | Extract many documents | `JsonMultiStreamExtractor<TRecord>` (`IEnumerable<Stream>` or `IEnumerable<JsonNamedStream>`) → one document per stream → `JsonReport.CurrentSourceName` → stream disposal | I1 I2 I3 I4 I8 |
| F4 | Load a JSON array | `JsonSingleStreamLoader<TRecord>` ctors → `LoadWorkerAsync` → `ItemLimit` → serialize each record into `ByteBufferWriter` → async flush → `IsDryRun` | I1 I2 I4 I7 I8 |
| F5 | Load JSON Lines | `JsonLineLoader<TRecord>` ctors (`Encoding`, `IsDryRun`) → `LoadWorkerAsync` → one line per record → flush | I1 I2 I4 I6 I7 I8 |
| F6 | Load many documents | `JsonMultiStreamLoader<TRecord>` (destination factory, `JsonNamedDestination`) → per item open → serialize → dispose → `ErrorPolicy` | I1 I2 I4 I7 I8 |
| F7 | Pipeline extensions | `EtlPipelineJsonSourceExtensions.JsonLineExtractor` / `JsonSingleStreamExtractor` and `EtlPipelineJsonSinkExtensions.JsonLineLoader` / `JsonSingleStreamLoader` → `FileStreams` / `LazyFileStream` (file opened on first write) → stage progress → disposal | I2 I3 I4 I9 |
| F8 | Progress, logging and metrics | base-class progress timer (driven in tests by TestKit's `ManualProgressTimerCore`) → `CreateProgressReport` → `JsonReport`; `JsonLogMessages`; `JsonMetrics` | I1 I3 |
| F9 | Serialization contract and AOT | `RecordTypeInfo.FromTypeInfo` / `FromOptions` (lazy resolution) → every worker → source-generated contexts in the AOT smoke example and integration tests | I9 I10 |
| F10 | Packaging and release | `Directory.Build.*` → csproj → PublicAPI analyzers → package-validation baseline / `Check-ApiCompatibility.ps1` → SourceLink / reproducible build → `release.yaml` | I10 I11 |
| F11 | CI gates | `pr.yaml` stages and coverage gate, `build-pr.ps1`, `tfm-parity.ps1`, stryker, fuzz, AOT smoke, benchmarks, doc-example compilation, CodeQL / Semgrep / DevSkim / gitleaks, protected-files guard | I11 I10 |
