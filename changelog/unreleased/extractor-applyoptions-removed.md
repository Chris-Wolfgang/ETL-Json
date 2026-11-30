type: internal

The single- and multi-stream extractors drop a private options helper that only null-checked; each constructor keeps the same `ArgumentNullException` for a missing `options`.
