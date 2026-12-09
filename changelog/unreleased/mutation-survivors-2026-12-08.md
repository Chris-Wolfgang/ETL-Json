type: internal

Mark the last unreachable branches in `JsonArrayElementReader` and `JsonSingleStreamLoader` as equivalent mutants, and test that a resumed UTF-16 or UTF-32 read keeps a U+FEFF at the resume offset.
