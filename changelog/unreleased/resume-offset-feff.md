type: fix

`JsonLineExtractor` resumed from `StartByteOffset` no longer drops a U+FEFF character at the resume offset, which left every later `CurrentByteOffset` of the run 3 bytes short; that line is now read as content, as in a fresh run.
