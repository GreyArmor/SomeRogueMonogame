using Xunit;

// The serialization tests exercise the static entity registry (including full save/load
// round-trips that clear it), so they must not run concurrently with each other.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
