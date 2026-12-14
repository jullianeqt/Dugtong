// A new test-class instance per test, so constructor setup and IDisposable.Dispose run around
// every test (the per-test isolation the suite was written for).
[assembly: FixtureLifeCycle(LifeCycle.InstancePerTestCase)]

// Test classes run in parallel with each other (tests within a class run one at a time), as under xUnit.
[assembly: Parallelizable(ParallelScope.Fixtures)]
