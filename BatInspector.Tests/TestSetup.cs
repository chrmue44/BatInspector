using System.IO;
using Xunit;

// App.Model, AppParams.Inst and DebugLog are global state: do not run tests in parallel
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace BatInspectorTests
{
  internal static class TestFiles
  {
    /// <summary>
    /// full path of a file in the TestData folder next to the test assembly
    /// </summary>
    public static string get(params string[] parts)
    {
      string path = Path.Combine(AppContext.BaseDirectory, "TestData", Path.Combine(parts));
      Assert.True(File.Exists(path), "test file missing: " + path);
      return path;
    }
  }
}
