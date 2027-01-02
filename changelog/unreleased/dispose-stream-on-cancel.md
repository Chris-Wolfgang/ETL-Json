type: fix

`JsonMultiStreamExtractor` now disposes the stream it just took from the source sequence when the run is cancelled before that stream is read.
