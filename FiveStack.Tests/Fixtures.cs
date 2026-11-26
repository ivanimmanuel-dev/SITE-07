namespace FiveStack.Tests;

// Shared paths to the test data copied next to the test assembly.
internal static class Fixtures
{
    // Three-row replay per device (for example temperature 24, 31, 26) used by the integration tests.
    public static string SimulationData { get; } =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "SimulationData");
}
