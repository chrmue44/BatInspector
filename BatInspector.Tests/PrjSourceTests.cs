using System.IO;
using BatInspector;
using BatInspector.Properties;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// proposals and checks of the window to create a project
  /// </summary>
  public class PrjSourceTests : IClassFixture<AppFixture>
  {
    readonly string _dir;
    readonly string _dstDir;

    public PrjSourceTests(AppFixture app)
    {
      _dir = app.createTempDir();
      _dstDir = app.createTempDir();
    }

    string createWav(string name)
    {
      string fullName = Path.Combine(_dir, name);
      Directory.CreateDirectory(Path.GetDirectoryName(fullName)!);
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 47999, new short[48000]);
      Assert.Equal(0, wav.saveFileAs(fullName));
      return fullName;
    }

    void createFiles(params string[] names)
    {
      foreach (string name in names)
        File.WriteAllText(Path.Combine(_dir, name), "");
    }

    // ---------- contents of the source directory ----------

    [Fact]
    public void directoryWithRecordings()
    {
      createWav("20250510_225950.wav");
      PrjSource src = new PrjSource(_dir);
      Assert.Null(src.Project);
      Assert.Equal(enLocSource.FIXED, src.LocSource);
      Assert.Equal("", src.LocFile);
      Assert.Equal("", src.RecorderId);
    }

    [Theory]
    [InlineData(enLocSource.GPX, "track.gpx", "track.gpx")]
    [InlineData(enLocSource.KML, "track.kml", "track.kml", "track.gpx", "track.txt")]
    [InlineData(enLocSource.GPX, "track.gpx", "track.gpx", "track.txt")]
    [InlineData(enLocSource.TXT, "track.txt", "track.txt")]
    [InlineData(enLocSource.FIXED, "", "track.doc")]
    public void fileWithPositions(enLocSource expected, string expectedFile, params string[] files)
    {
      createFiles(files);
      PrjSource src = new PrjSource(_dir);
      Assert.Equal(expected, src.LocSource);
      Assert.Equal(expectedFile, Path.GetFileName(src.LocFile));
    }

    [Fact]
    public void directoryWithProject()
    {
      createWav(Path.Combine(AppParams.DIR_WAVS, "20250510_225950.wav"));
      createFiles("track.gpx");
      Project prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length);
      prj.fillFromDirectory(new DirectoryInfo(_dir), AppParams.DIR_WAVS, "", "");
      prj.writePrjFile();
      string prjFile = Assert.Single(Directory.GetFiles(_dir, "*" + AppParams.EXT_BATSPY));

      PrjSource src = new PrjSource(_dir);
      Assert.NotNull(src.Project);
      Assert.True(src.Project!.Ok);
      Assert.Equal(Path.GetFileNameWithoutExtension(prjFile), src.PrjName);
      // only used if the positions of the project shall be overwritten
      Assert.Equal(enLocSource.GPX, src.LocSource);
    }

    [Theory]
    [InlineData("2025-05-10 Wald, Nord", "2025-05-10_Wald__Nord")]
    [InlineData("_raw", "_raw")]
    [InlineData("E:\\", "E")]            // SD card
    public void projectName(string dirName, string expected)
    {
      Assert.Equal(expected, PrjSource.createPrjName(dirName));
      Assert.True(PrjSource.isValidPrjName(expected));
    }

    // ---------- time filter ----------

    [Theory]
    [InlineData(false, "2025-05-10 22:59", "2025-05-11 04:31")]
    [InlineData(true, "2025-05-09 21:00", "2025-05-11 04:31")]
    public void timeRange(bool subDirs, string expStart, string expEnd)
    {
      createWav("20250511_043010.wav");
      createWav("20250510_225950.wav");
      createWav(Path.Combine("sub", "20250509_210000.wav"));
      Assert.True(PrjSource.getTimeRange(_dir, subDirs, out DateTime start, out DateTime end));
      Assert.Equal(DateTime.Parse(expStart), start);
      Assert.Equal(DateTime.Parse(expEnd), end);

      // with this proposal all recordings are imported
      PrjInfo info = createInfo();
      info.IncludeSubDirs = subDirs;
      info.StartTime = start;
      info.EndTime = end;
      Assert.True(Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]));
      Assert.Equal(subDirs ? 3 : 2, Directory.GetFiles(Path.Combine(_dstDir, "Test", AppParams.DIR_WAVS), "*.wav").Length);
    }

    [Fact]
    public void timeRangeWithFullMinutes()
    {
      createWav("20250510_225900.wav");
      Assert.True(PrjSource.getTimeRange(_dir, false, out DateTime start, out DateTime end));
      Assert.Equal(new DateTime(2025, 5, 10, 22, 59, 0), start);
      Assert.Equal(start, end);
    }

    [Fact]
    public void timeRangeWithoutRecordings()
    {
      createFiles("notes.txt");
      Assert.False(PrjSource.getTimeRange(_dir, true, out _, out _));
      Assert.False(PrjSource.getTimeRange(Path.Combine(_dir, "missing"), true, out _, out _));
    }

    // ---------- check of the parameters ----------

    PrjInfo createInfo()
    {
      return new PrjInfo
      {
        Name = "Test",
        SrcDir = _dir,
        DstDir = _dstDir,
        RecorderId = "SN01",
        MaxFileLenSec = 5,
        MaxFileCnt = 30,
        OverwriteLocation = true,
        StartTime = DateTime.MinValue,
        EndTime = DateTime.MaxValue
      };
    }

    static void checkError(string expected, PrjInfo info, string lat = "49.5", string lon = "8° 30.0 E")
    {
      bool ok = PrjSource.check(info, lat, lon, out string errText);
      Assert.Equal(expected == "", ok);
      if (expected == "")
        Assert.Equal("", errText);
      else
        Assert.StartsWith(expected, errText);
    }

    [Fact]
    public void validParameters()
    {
      createWav("20250510_225950.wav");
      PrjInfo info = createInfo();
      checkError("", info);
      Assert.Equal(49.5, info.Latitude, 6);
      Assert.Equal(8.5, info.Longitude, 6);

      // the fixed position is not needed in this case
      createFiles("track.gpx");
      info.LocSourceGpx = true;
      info.GpxFile = Path.Combine(_dir, "track.gpx");
      checkError("", info, "", "");
      Assert.Equal(0, info.Latitude);
    }

    [Fact]
    public void invalidParameters()
    {
      createWav("20250510_225950.wav");
      void check(string expected, Action<PrjInfo> change)
      {
        PrjInfo info = createInfo();
        change(info);
        checkError(expected, info);
      }
      check(MyResources.frmCreatePrjSrcNotFound, i => i.SrcDir = "");
      check(MyResources.frmCreatePrjSrcNotFound, i => i.SrcDir = Path.Combine(_dir, "missing"));
      check(MyResources.frmCreateRecorderInfoEmpty, i => i.RecorderId = "");
      check(MyResources.frmCreateDestFolderEmpty, i => i.DstDir = "");
      check(MyResources.frmCreatePrjNameInvalid, i => i.Name = "");
      check(MyResources.frmCreatePrjNameInvalid, i => i.Name = "a:b");
      check(MyResources.frmCreatePrjInvalidLimits, i => i.MaxFileCnt = 0);
      check(MyResources.frmCreatePrjInvalidLimits, i => i.MaxFileLenSec = 0);
      check(MyResources.gpxFileError, i => i.LocSourceKml = true);
      check(MyResources.frmCreatePrjInvalidTime, i => { i.StartTime = new DateTime(2025, 5, 11); i.EndTime = new DateTime(2025, 5, 10); });
      check(MyResources.frmCreatePrjNoFiles, i => i.StartTime = new DateTime(2025, 5, 11));
      checkError(MyResources.LatitudeFormatError, createInfo(), "");
      checkError(MyResources.LongitudeFormatError, createInfo(), "49.5", "200");
    }

    // an existing project must not be mixed with the new recordings
    [Fact]
    public void projectAlreadyExists()
    {
      createWav("20250510_225950.wav");
      PrjInfo info = createInfo();
      checkError("", info);
      Assert.True(Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]));
      checkError(MyResources.frmCreatePrjExists, info);
      info.Name = "Test2";
      checkError("", info);

      // import of a project to its own directory
      info = new PrjInfo { Name = "Test", SrcDir = Path.Combine(_dstDir, "Test"), DstDir = _dstDir, IsProjectFolder = true, MaxFileCnt = 30, MaxFileLenSec = 5 };
      checkError(MyResources.frmCreatePrjExists, info);
      info.DstDir = _dir;
      checkError("", info, "", "");      // neither recorder nor position are needed
    }
  }
}
