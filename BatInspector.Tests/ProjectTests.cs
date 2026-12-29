using System.Globalization;
using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// initializes the global application state (AppParams, App.Model) with files in a temporary
  /// directory. The settings and data of the installed application are neither read nor written.
  /// </summary>
  public class AppFixture : IDisposable
  {
    // located next to the test assembly, because AppParams adapts all paths to the drive of the program
    readonly string _root = Path.Combine(AppContext.BaseDirectory, "tmp", Path.GetRandomFileName());

    public AppFixture()
    {
      string dataPath = createDir("appdata");
      string userPath = createDir("user");
      string infoPath = createDir("user", AppParams.DIR_BAT_INFO);
      createDir("appdata", "log");
      createDir("appdata", "setup", AppParams.DIR_SCRIPT);
      string datPath = createDir("appdata", "dat");
      File.Copy(TestFiles.get("dat", "default_model_params.xml"), Path.Combine(datPath, "default_model_params.xml"));
      File.Copy(TestFiles.get("dat", "batinfo.json"), Path.Combine(infoPath, "batinfo.json"));
      File.Copy(TestFiles.get("dat", "BatSpeciesRegions.json"), Path.Combine(infoPath, "BatSpeciesRegions.json"));

      AppParams.AppDataPath = dataPath;
      AppParams.AppParamsPath = userPath;
      AppParams.LogDataPath = Path.Combine(dataPath, "log");
      AppParams pars = new AppParams
      {
        ScriptInventoryPath = createDir("user", AppParams.DIR_SCRIPT),
        BatInfoPath = infoPath
      };
      pars.save();
      // do not use AppParams.load(), it would load the settings of the installed application
      AppParams.loadFrom(pars.FileName);
      App.Model = new ViewModel();
    }

    /// <summary>
    /// create a new empty directory which is removed after the tests
    /// </summary>
    public string createTempDir()
    {
      return createDir(Path.GetRandomFileName());
    }

    string createDir(params string[] parts)
    {
      string path = Path.Combine(_root, Path.Combine(parts));
      Directory.CreateDirectory(path);
      return path;
    }

    public void Dispose()
    {
      try
      {
        Directory.Delete(_root, true);
      }
      catch (IOException) { }  // a file still in use must not let the tests fail
    }
  }

  public class ProjectTests : IClassFixture<AppFixture>
  {
    const string WAV1 = "20220816_0027.wav";
    const string WAV2 = "20220906_0005.wav";

    readonly string _srcDir;
    readonly string _dstDir;
    readonly string _splitDir;

    public ProjectTests(AppFixture app)
    {
      _srcDir = app.createTempDir();
      _dstDir = app.createTempDir();
      _splitDir = app.createTempDir();
      foreach (string name in new string[] { WAV1, WAV2 })
        File.Copy(TestFiles.get("srcwav", name), Path.Combine(_srcDir, name));
    }

    PrjInfo createInfo()
    {
      return new PrjInfo
      {
        Name = "Test",
        SrcDir = _srcDir,
        DstDir = _dstDir,
        MaxFileLenSec = 5,
        MaxFileCnt = 30,
        Notes = "12°C, bedeckt; Uferbereich Waldweiher",
        Location = "Seeheim",
        Latitude = 49.123,
        Longitude = 8.123,
        // the file names contain no valid time, therefore the file date is used
        StartTime = new DateTime(2000, 1, 1),
        EndTime = new DateTime(2100, 1, 1),
        WavSubDir = AppParams.DIR_WAVS,
      };
    }

    static bool createPrj(PrjInfo info)
    {
      // false: do not open a message box if the file names contain no time
      return Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0], false);
    }

    static string[] getFileNames(string dir, string pattern)
    {
      return Directory.GetFiles(dir, pattern).Select(f => Path.GetFileName(f)).OrderBy(f => f).ToArray();
    }

    [Fact]
    public void createPrjFromWavs()
    {
      Assert.True(createPrj(createInfo()));

      string prjDir = Path.Combine(_dstDir, "Test");
      string wavDir = Path.Combine(prjDir, AppParams.DIR_WAVS);
      Assert.Equal(new string[] { "Test.batspy" }, getFileNames(prjDir, "*.batspy"));
      Assert.Equal(new string[] { WAV1, WAV2 }, getFileNames(wavDir, "*.wav"));
      Assert.Equal(new string[] { "20220816_0027.xml", "20220906_0005.xml" }, getFileNames(wavDir, "*.xml"));

      // source files remain unchanged
      Assert.Equal(new string[] { WAV1, WAV2 }, getFileNames(_srcDir, "*"));
      Assert.Equal(File.ReadAllBytes(Path.Combine(_srcDir, WAV1)), File.ReadAllBytes(Path.Combine(wavDir, WAV1)));
    }

    [Fact]
    public void createdPrjCanBeRead()
    {
      PrjInfo info = createInfo();
      Assert.True(createPrj(info));

      Project prj = new Project(false, App.Model.DefaultModelParams[0], 1, AppParams.DIR_WAVS);
      prj.readPrjFile(Path.Combine(_dstDir, "Test"));
      Assert.True(prj.Ok);
      Assert.Equal(info.Notes, prj.Notes);
      Assert.Equal(info.Location, prj.Location);

      prj.initPrjRecordsFromWavFiles();   // same sequence as in ViewModel.initProject()
      Assert.Equal(new string[] { WAV1, WAV2 }, prj.getRecords().Select(r => r.File).OrderBy(f => f).ToArray());

      BatRecord rec = PrjMetaData.retrieveMetaData(prj, WAV1);
      Assert.Equal("49.123 8.123", rec.GPS.Position);
      Assert.Equal(WAV1, rec.FileName);
    }

    [Fact]
    public void filesOutsideTimeRangeAreIgnored()
    {
      PrjInfo info = createInfo();
      File.SetLastWriteTime(Path.Combine(_srcDir, WAV1), new DateTime(2022, 8, 16, 22, 0, 0));
      File.SetLastWriteTime(Path.Combine(_srcDir, WAV2), new DateTime(2022, 9, 6, 22, 0, 0));
      info.StartTime = new DateTime(2022, 9, 1);
      info.EndTime = new DateTime(2022, 9, 30);
      Assert.True(createPrj(info));

      string wavDir = Path.Combine(_dstDir, "Test", AppParams.DIR_WAVS);
      Assert.Equal(new string[] { WAV2 }, getFileNames(wavDir, "*.wav"));
    }

    // recording length [s], expected length of the parts [s] for a max. length of 5 s
    [Theory]
    [InlineData(4.9, new double[] { 4.9 })]
    [InlineData(5.9, new double[] { 5, 0.9 })]
    [InlineData(10.9, new double[] { 5, 5, 0.9 })]
    [InlineData(20, new double[] { 5, 5, 5, 5 })]
    [InlineData(10.005, new double[] { 5, 5.005 })]   // no tiny file for the last few samples
    public void longRecordingsAreSplit(double length, double[] expected)
    {
      const int SAMPLE_RATE = 48000;
      short[] samples = new short[(int)Math.Round(length * SAMPLE_RATE)];
      for (int i = 0; i < samples.Length; i++)
        samples[i] = (short)(i % 30011);
      WavFile wav = new WavFile();
      wav.createFile(SAMPLE_RATE, 0, samples.Length - 1, samples);
      wav.saveFileAs(Path.Combine(_splitDir, "20250510_225950.wav"));

      PrjInfo info = createInfo();
      info.SrcDir = _splitDir;
      info.MaxFileLenSec = 5;
      Assert.True(createPrj(info));

      string wavDir = Path.Combine(_dstDir, "Test", AppParams.DIR_WAVS);
      string[] names = getFileNames(wavDir, "*.wav");
      Assert.Equal(expected.Length, names.Length);
      Assert.Equal(expected.Length, getFileNames(wavDir, "*.xml").Length);

      List<short> allSamples = new List<short>();
      for (int i = 0; i < names.Length; i++)
      {
        string fullName = Path.Combine(wavDir, names[i]);
        WavFile part = new WavFile();
        Assert.Equal(0, part.readFile(fullName));
        Assert.Equal(expected[i], (double)part.AudioSamples.Length / SAMPLE_RATE, 6);
        allSamples.AddRange(part.AudioSamples);

        BatRecord rec = PrjMetaData.retrieveMetaData(fullName, enMetaData.XML);
        DateTime start = new DateTime(2025, 5, 10, 22, 59, 50).AddSeconds(i * 5);
        Assert.Equal(start.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), rec.DateTime);
        Assert.Equal(names[i], rec.FileName);
        Assert.Equal(expected[i], double.Parse(rec.Duration.Replace(" Sec", ""), CultureInfo.InvariantCulture), 6);
        Assert.Equal("49.123 8.123", rec.GPS.Position);
      }
      // nothing may be lost
      Assert.Equal(samples, allSamples.ToArray());
    }

    [Fact]
    public void guanoDataIsKeptInSplitFiles()
    {
      const int SAMPLE_RATE = 48000;
      string name = Path.Combine(_splitDir, "20250510_225950.wav");
      WavFile wav = new WavFile();
      wav.createFile(SAMPLE_RATE, 0, 6 * SAMPLE_RATE - 1, new short[6 * SAMPLE_RATE]);
      wav.saveFileAs(name);
      GuanoHelper.append(name, "GUANO|Version:1.0\nTimestamp:2025-05-10T22:59:57\nLoc Position:49.5 8.6\nHumidity:71.5\n");

      PrjInfo info = createInfo();
      info.SrcDir = _splitDir;
      info.MaxFileLenSec = 5;
      Assert.True(createPrj(info));

      string part = Path.Combine(_dstDir, "Test", AppParams.DIR_WAVS, "20250510_225950_001.wav");
      BatRecord rec = PrjMetaData.retrieveMetaData(part, enMetaData.GUANO);
      Assert.Equal("2025-05-10T23:00:02", rec.DateTime);
      Assert.Equal("49.5 8.6", rec.GPS.Position);
      Assert.Equal("71.5", rec.Humidity);
    }

    /// <summary>
    /// create a project from a single file with Guano data and read it
    /// </summary>
    Project createGuanoPrj(PrjInfo info, string guano)
    {
      string name = Path.Combine(_splitDir, "20250510_225950.wav");
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 47999, new short[48000]);
      wav.saveFileAs(name);
      GuanoHelper.append(name, guano);
      info.SrcDir = _splitDir;
      Assert.True(createPrj(info));
      Project prj = new Project(false, App.Model.DefaultModelParams[0], 1, AppParams.DIR_WAVS);
      prj.readPrjFile(Path.Combine(_dstDir, "Test"));
      Assert.True(prj.Ok);
      return prj;
    }

    [Theory]
    [InlineData(enMetaData.XML)]
    [InlineData(enMetaData.GUANO)]
    public void creatorAndMetaDataAreSaved(enMetaData metaData)
    {
      PrjInfo info = createInfo();
      info.Creator = "Chris";
      info.MetaData = metaData;
      Project prj = createGuanoPrj(info, "GUANO|Version:1.0\n");
      Assert.Equal("Chris", prj.CreatedBy);
      Assert.Equal(metaData, prj.MetaData);
      Assert.Equal(info.Notes, prj.Notes);
      Assert.Equal(info.Location, prj.Location);
    }

    [Theory]
    [InlineData("", "49.123 8.123")]                               // from XML
    [InlineData("Loc Position:0.000000 0.000000\n", "49.123 8.123")]   // no GPS fix
    [InlineData("Loc Position:50.5 9.25\n", "50.5 9.25")]
    public void missingGuanoValuesAreReadFromXml(string guanoPosition, string expected)
    {
      PrjInfo info = createInfo();
      info.MetaData = enMetaData.GUANO;
      info.RecorderId = "SN01";
      Project prj = createGuanoPrj(info, "GUANO|Version:1.0\nTimestamp:2026-07-10T21:30:01+02:00\n" + guanoPosition + "Humidity:71.5\n");

      BatRecord rec = PrjMetaData.retrieveMetaData(prj, "20250510_225950.wav");
      Assert.Equal(expected, rec.GPS.Position);
      Assert.Equal("2026-07-10T21:30:01", rec.DateTime);   // without time zone
      Assert.Equal("71.5", rec.Humidity);
      Assert.Equal("SN01", rec.SN);
      Assert.Equal("48000 Hz", rec.Samplerate);
    }

    [Fact]
    public void overwrittenLocationIsUsedInGuanoPrj()
    {
      PrjInfo info = createInfo();
      info.MetaData = enMetaData.GUANO;
      info.OverwriteLocation = true;
      Project prj = createGuanoPrj(info, "GUANO|Version:1.0\nLoc Position:50.5 9.25\nMake:Müller\n");

      BatRecord rec = PrjMetaData.retrieveMetaData(prj, "20250510_225950.wav");
      Assert.Equal("49.123 8.123", rec.GPS.Position);
      string wavName = Path.Combine(_dstDir, "Test", AppParams.DIR_WAVS, "20250510_225950.wav");
      Assert.Equal("GUANO|Version:1.0\nLoc Position:49.123 8.123\nMake:Müller\n", GuanoHelper.read(wavName));
      WavFile wav = new WavFile();
      Assert.Equal(0, wav.readFile(wavName));
      Assert.Equal(48000, wav.AudioSamples.Length);
      // the source file must not be changed
      Assert.Contains("Loc Position:50.5 9.25", GuanoHelper.read(Path.Combine(_splitDir, "20250510_225950.wav")));
    }
  }
}
