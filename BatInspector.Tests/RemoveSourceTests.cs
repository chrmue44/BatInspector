using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// option 'remove source' when creating a project: no recording may get lost
  /// </summary>
  public class RemoveSourceTests : IClassFixture<AppFixture>
  {
    const string INSIDE = "20250510_225950";
    const string OUTSIDE = "20240510_225950";    // not within the selected time span

    readonly string _src;
    readonly string _dst;

    public RemoveSourceTests(AppFixture app)
    {
      _src = app.createTempDir();
      _dst = app.createTempDir();
    }

    string WavDir { get { return Path.Combine(_dst, "Test", AppParams.DIR_WAVS); } }

    string createFile(string name, int size = 20000)
    {
      string fullName = Path.Combine(_src, name);
      Directory.CreateDirectory(Path.GetDirectoryName(fullName)!);
      if (Path.GetExtension(name) == ".wav")
      {
        WavFile wav = new WavFile();
        wav.createFile(48000, 0, 47999, new short[48000]);
        wav.saveFileAs(fullName);
      }
      else
        File.WriteAllBytes(fullName, new byte[size]);
      return fullName;
    }

    void createPrj(bool removeSource = true, bool subDirs = false)
    {
      Assert.True(tryCreatePrj(removeSource, subDirs));
    }

    bool tryCreatePrj(bool removeSource, bool subDirs)
    {
      PrjInfo info = new PrjInfo
      {
        Name = "Test",
        SrcDir = _src,
        DstDir = _dst,
        MaxFileLenSec = 5,
        MaxFileCnt = 30,
        Latitude = 49.123,
        Longitude = 8.123,
        StartTime = new DateTime(2025, 1, 1),
        EndTime = new DateTime(2026, 1, 1),
        WavSubDir = AppParams.DIR_WAVS,
        RemoveSource = removeSource,
        IncludeSubDirs = subDirs
      };
      return Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]);
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".raw")]
    public void sourceIsRemovedIfEverythingIsTransferred(string ext)
    {
      createFile(INSIDE + ext);
      createPrj();
      Assert.False(Directory.Exists(_src));
      Assert.True(File.Exists(Path.Combine(WavDir, INSIDE + ".wav")));
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".raw")]
    public void recordingsOutsideTimeSpanAreKept(string ext)
    {
      string inside = createFile(INSIDE + ext);
      string outside = createFile(OUTSIDE + ext);
      createPrj();
      Assert.True(File.Exists(outside));
      Assert.False(File.Exists(inside));
      Assert.True(File.Exists(Path.Combine(WavDir, INSIDE + ".wav")));
      Assert.False(File.Exists(Path.Combine(WavDir, OUTSIDE + ".wav")));
    }

    [Fact]
    public void recordingsInSubDirAreKept()
    {
      createFile(INSIDE + ".wav");
      string sub = createFile(Path.Combine("sub", INSIDE + ".wav"));
      createPrj();
      Assert.True(File.Exists(sub));
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".raw")]
    public void recordingWithSameNameIsKept(string ext)
    {
      createFile(INSIDE + ext);
      createFile(Path.Combine("sub", INSIDE + ext));
      createPrj(true, true);
      Assert.Single(Directory.GetFiles(_src, "*" + ext, SearchOption.AllDirectories));
    }

    [Fact]
    public void otherFormatsAreKept()
    {
      createFile(INSIDE + ".wav");
      string flac = createFile(INSIDE + ".FLAC");
      createPrj();
      Assert.True(File.Exists(flac));
    }

    [Fact]
    public void tooShortRawFileIsKept()
    {
      createFile(INSIDE + ".raw");
      string tooShort = createFile("20250510_230050.raw", 100);
      createPrj();
      Assert.True(File.Exists(tooShort));
    }

    [Fact]
    public void rawFileIsKeptIfConversionFails()
    {
      string raw = createFile(INSIDE + ".raw");
      // a directory with the name of the destination file causes an error when writing the file
      Directory.CreateDirectory(Path.Combine(WavDir, INSIDE + ".wav"));
      tryCreatePrj(true, false);
      Assert.True(File.Exists(raw));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void locationFileIsKeptForRemainingRecordings(bool hasRemaining)
    {
      createFile(INSIDE + ".wav");
      if (hasRemaining)
        createFile(OUTSIDE + ".wav");
      string gpx = Path.Combine(_src, "track.gpx");
      File.WriteAllText(gpx, "<gpx></gpx>");
      createPrj();
      Assert.Equal(hasRemaining, File.Exists(gpx));
      Assert.True(File.Exists(Path.Combine(_dst, "Test", "track.gpx")));
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".raw")]
    public void nothingIsRemovedWithoutOption(string ext)
    {
      string file = createFile(INSIDE + ext);
      createPrj(false);
      Assert.True(File.Exists(file));
    }
  }
}
