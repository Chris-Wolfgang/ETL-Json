type: fix

`JsonMultiStreamExtractor` no longer takes another stream from the source sequence once the run is cancelled, and disposes a stream handed over while cancellation arrives. Cancelling after the last record now throws `OperationCanceledException` instead of completing.
