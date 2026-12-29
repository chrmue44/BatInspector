using System.IO;
using libParser;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// file functions of libParser.Utils, all files are created in a temporary directory
  /// </summary>
  public class UtilsFileTests : IDisposable
  {
    static readonly DateTime OLD = new DateTime(2024, 1, 1, 12, 0, 0);
    static readonly DateTime NEW = new DateTime(2024, 6, 1, 12, 0, 0);

    readonly string _dir = Directory.CreateTempSubdirectory("BatInspectorTest").FullName;
    readonly string _src;
    readonly string _dst;

    public UtilsFileTests()
    {
      _src = Path.Combine(_dir, "src");
      _dst = Path.Combine(_dir, "dst");
      Directory.CreateDirectory(_src);
      Directory.CreateDirectory(_dst);
    }

    public void Dispose()
    {
      Directory.Delete(_dir, true);
    }

    static string create(string dir, string name, string content, DateTime time)
    {
      Directory.CreateDirectory(dir);
      string path = Path.Combine(dir, name);
      File.WriteAllText(path, content);
      File.SetLastWriteTime(path, time);
      return path;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void copyOrMoveFile(bool removeSrc)
    {
      string file = create(_src, "a.txt", "content", OLD);
      Utils.copyFiles(new string[] { file }, _dst, removeSrc);
      Assert.Equal("content", File.ReadAllText(Path.Combine(_dst, "a.txt")));
      Assert.Equal(!removeSrc, File.Exists(file));
    }

    [Theory]
    [InlineData(true, true, "src")]      // source is newer
    [InlineData(true, false, "dst")]     // source is newer, but overwriting not allowed
    [InlineData(false, true, "dst")]     // source is older
    public void copyToExistingFile(bool srcIsNewer, bool overWriteIfNewer, string expected)
    {
      string file = create(_src, "a.txt", "src", srcIsNewer ? NEW : OLD);
      string dest = create(_dst, "a.txt", "dst", srcIsNewer ? OLD : NEW);
      Utils.copyFiles(new string[] { file }, _dst, false, overWriteIfNewer, true);
      Assert.Equal(expected, File.ReadAllText(dest));
      Assert.Equal("src", File.ReadAllText(file));
    }

    [Fact]
    public void moveNewerFileToExistingFile()
    {
      string file = create(_src, "a.txt", "src", NEW);
      string dest = create(_dst, "a.txt", "dst", OLD);
      Utils.copyFiles(new string[] { file }, _dst, true, true, true);
      Assert.Equal("src", File.ReadAllText(dest));
      Assert.False(File.Exists(file));
    }

    // nothing may be lost: both files are kept and the other files are moved
    [Theory]
    [InlineData(true, false)]     // source is newer, but overwriting not allowed
    [InlineData(false, true)]     // source is older
    public void moveToExistingFileKeepsBothFiles(bool srcIsNewer, bool overWriteIfNewer)
    {
      string file1 = create(_src, "a.txt", "src", srcIsNewer ? NEW : OLD);
      string file2 = create(_src, "b.txt", "b", OLD);
      string dest = create(_dst, "a.txt", "dst", srcIsNewer ? OLD : NEW);
      Utils.copyFiles(new string[] { file1, file2 }, _dst, true, overWriteIfNewer, true);
      Assert.Equal("dst", File.ReadAllText(dest));
      Assert.Equal("src", File.ReadAllText(file1));
      Assert.Equal("b", File.ReadAllText(Path.Combine(_dst, "b.txt")));
      Assert.False(File.Exists(file2));
    }

    [Fact]
    public void missingFileDoesNotStopCopying()
    {
      string file = create(_src, "a.txt", "content", OLD);
      Utils.copyFiles(new string[] { Path.Combine(_src, "missing.txt"), file }, _dst);
      Assert.Equal(new string[] { "a.txt" }, Directory.GetFiles(_dst).Select(n => Path.GetFileName(n)).ToArray());
    }

    [Fact]
    public void copyFilesFromFileInfo()
    {
      create(_src, "a.txt", "a", OLD);
      create(_src, "b.txt", "b", OLD);
      Utils.copyFiles(new DirectoryInfo(_src).GetFiles(), _dst);
      Assert.Equal(2, Directory.GetFiles(_dst).Length);
    }

    void createTree()
    {
      create(_src, "a.txt", "a", NEW);
      create(Path.Combine(_src, "sub", "subsub"), "b.txt", "b", NEW);
      create(_dst, "a.txt", "old", OLD);
    }

    [Theory]
    [InlineData(false, "old")]
    [InlineData(true, "a")]
    public void copyFolder(bool overwriteIfNewer, string expected)
    {
      createTree();
      Utils.CopyFolder(_src, _dst, overwriteIfNewer, true);
      Assert.Equal("b", File.ReadAllText(Path.Combine(_dst, "sub", "subsub", "b.txt")));
      Assert.Equal(expected, File.ReadAllText(Path.Combine(_dst, "a.txt")));
    }

    [Fact]
    public void copyDirAlwaysOverwrites()
    {
      createTree();
      Utils.CopyDir(_src, _dst);
      Assert.Equal("b", File.ReadAllText(Path.Combine(_dst, "sub", "subsub", "b.txt")));
      Assert.Equal("a", File.ReadAllText(Path.Combine(_dst, "a.txt")));
    }

    [Fact]
    public void createTempDirectory()
    {
      string dir1 = Utils.CreateTempDirectory();
      string dir2 = Utils.CreateTempDirectory();
      try
      {
        Assert.True(Directory.Exists(dir1));
        Assert.True(Directory.Exists(dir2));
        Assert.NotEqual(dir1, dir2);
      }
      finally
      {
        Directory.Delete(dir1);
        Directory.Delete(dir2);
      }
    }

    [Fact]
    public void inputList()
    {
      string file = create(_src, "list.txt", "\"first.wav\"\r\n\r\nsecond.wav\r\n", OLD);
      Assert.Equal(new string[] { "first.wav", "second.wav" }, Utils.getInpList(file).ToArray());
      Assert.Equal(0, Utils.getInpList(Path.Combine(_src, "missing.txt")).Count);
    }

    // the paths do not have to exist
    [Theory]
    [InlineData(@"C:\data\query", @"C:\data\prj\Records\a.wav", @"..\prj\Records\a.wav")]
    [InlineData(@"C:\data", @"C:\data\prj", "prj")]
    [InlineData(@"C:\data\", @"C:\data\prj", "prj")]
    [InlineData(@"C:\data\a\b", @"C:\data", @"..\..")]
    [InlineData(@"C:\data", @"C:\data", ".")]
    [InlineData(@"C:\data", @"D:\data\a.wav", @"D:\data\a.wav")]   // other drive
    public void relativePath(string relativeTo, string path, string expected)
    {
      Assert.Equal(expected, Utils.relativePath(relativeTo, path));
    }
  }
}
