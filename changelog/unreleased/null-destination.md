type: fix

`JsonMultiStreamLoader` now fails with an `InvalidOperationException` that names the item index when the destination factory returns `null`, instead of a bare `NullReferenceException`.
