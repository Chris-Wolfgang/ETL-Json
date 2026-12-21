type: internal

Remove the test-only progress-timer constructors and `CreateProgressTimer` overrides from every stage; stages now use the base class's progress timer unchanged, so runtime behaviour is identical.
