using System.IO;
using System.Text.RegularExpressions;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// import of an existing project (BatSpy or Elekon) with the options to change positions and recordings
  /// </summary>
  public class ImportPrjTests : IClassFixture<AppFixture>
  {
    const string WAV1 = "20250510_225950.wav";
    const string WAV2 = "20250510_230050.wav";    // is split into two parts
    const string GUANO = "GUANO|Version:1.0\nTimestamp:2025-05-10T22:59:50+02:00\nLoc Position:10.5 20.5\n";

    readonly string _srcDir;
    readonly string _dstDir;

    public ImportPrjTests(AppFixture app)
    {
      _srcDir = app.createTempDir();
      _dstDir = app.createTempDir();
    }

    static string createWav(string dir, string name, int seconds, short value)
    {
      string fullName = Path.Combine(dir, name);
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, seconds * 48000 - 1, Enumerable.Repeat(value, seconds * 48000).ToArray());
      Assert.Equal(0, wav.saveFileAs(fullName));
      return fullName;
    }

    static short[] samples(string name)
    {
      WavFile wav = new WavFile();
      Assert.Equal(0, wav.readFile(name));
      return wav.AudioSamples;
    }

    PrjInfo createInfo()
    {
      return new PrjInfo
      {
        Name = Path.GetFileName(_srcDir),    // name of the project file
        SrcDir = _srcDir,
        DstDir = _dstDir,
        IsProjectFolder = true,
        MaxFileLenSec = 5,
        MaxFileCnt = 30,
        Latitude = 49.5,
        Longitude = 8.5,
        StartTime = DateTime.MinValue,
        EndTime = DateTime.MaxValue
      };
    }

    /// <param name="micAmplitude">constant frequency response of the microphone [dB], null: none</param>
    string createSrcProject(bool guano, double? micAmplitude = null, short value = 10000)
    {
      string wavDir = Path.Combine(_srcDir, AppParams.DIR_WAVS);
      Directory.CreateDirectory(wavDir);
      foreach (string wav in new string[] { createWav(wavDir, WAV1, 1, value), createWav(wavDir, WAV2, 7, value) })
      {
        if (guano)
          GuanoHelper.append(wav, GUANO);
        else
          ElekonInfoFile.create(wav, 10.5, 20.5, new DateTime(2025, 5, 10, 22, 59, 50), "SN01");
      }
      Project prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length);
      prj.fillFromDirectory(new DirectoryInfo(_srcDir), AppParams.DIR_WAVS, "", "");
      string prjFile = Assert.Single(Directory.GetFiles(_srcDir, "*" + AppParams.EXT_BATSPY));
      string xml = File.ReadAllText(prjFile);
      if (guano)
        xml = replace(xml, @"<MetaData>.*?</MetaData>|<MetaData />|</BatExplorerProjectFile>", "<MetaData>Guano</MetaData>" +
                      (xml.Contains("<MetaData") ? "" : "</BatExplorerProjectFile>"));
      if (micAmplitude != null)
        xml = replace(xml, @"<FrequencyResponse />", "<FrequencyResponse>" +
                      $"<Point Frequency=\"0\" Amplitude=\"{micAmplitude}\" />" +
                      $"<Point Frequency=\"200000\" Amplitude=\"{micAmplitude}\" /></FrequencyResponse>");
      File.WriteAllText(prjFile, xml);
      Assert.Equal(guano ? enMetaData.GUANO : enMetaData.XML, Project.createFrom(_srcDir).MetaData);
      return wavDir;
    }

    static string replace(string text, string pattern, string value)
    {
      Assert.Matches(pattern, text);
      return new Regex(pattern).Replace(text, value, 1);
    }

    string import(PrjInfo info)
    {
      Assert.True(Project.copyFromBatspy(info, App.Model.DefaultModelParams[0]));
      string wavDir = Path.Combine(info.DstDir, info.Name, AppParams.DIR_WAVS);
      Assert.Equal(new string[] { WAV1, "20250510_230050_000.wav", "20250510_230050_001.wav" },
                   Directory.GetFiles(wavDir, "*.wav").Select(f => Path.GetFileName(f)).Order());
      Assert.Single(Directory.GetFiles(Path.Combine(info.DstDir, info.Name), "*" + AppParams.EXT_BATSPY));
      return wavDir;
    }

    static string[] positions(string wavDir, enMetaData metaData)
    {
      return Directory.GetFiles(wavDir, "*.wav").Order().Select(f => PrjMetaData.retrieveMetaData(f, metaData).GPS.Position).ToArray();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void overwritePosition(bool guano, bool overwrite)
    {
      enMetaData metaData = guano ? enMetaData.GUANO : enMetaData.XML;
      string srcWavDir = createSrcProject(guano);
      PrjInfo info = createInfo();
      info.OverwriteLocation = overwrite;
      string wavDir = import(info);
      string expected = overwrite ? "49.5 8.5" : "10.5 20.5";
      Assert.Equal(new string[] { expected, expected, expected }, positions(wavDir, metaData));
      Assert.Equal(new string[] { "10.5 20.5", "10.5 20.5" }, positions(srcWavDir, metaData));
    }

    [Fact]
    public void positionFromGpxFile()
    {
      createSrcProject(true);
      // 22:59:50 (+02:00) = 20:59:50 UTC
      string gpx = Path.Combine(_srcDir, "track.gpx");
      File.WriteAllText(gpx, "<?xml version=\"1.0\"?><gpx><metadata/><trk><name>a</name><extensions/><trkseg>" +
        "<trkpt lat=\"50.25\" lon=\"9.25\"><ele>1</ele><time>2025-05-10T20:59:00Z</time></trkpt>" +
        "<trkpt lat=\"50.25\" lon=\"9.25\"><ele>1</ele><time>2025-05-10T21:30:00Z</time></trkpt></trkseg></trk></gpx>");
      PrjInfo info = createInfo();
      info.OverwriteLocation = true;
      info.LocSourceGpx = true;
      info.GpxFile = gpx;
      Assert.All(positions(import(info), enMetaData.GUANO), p => Assert.Equal("50.25 9.25", p));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void correctMicrophone(bool correct)
    {
      string srcWavDir = createSrcProject(false, 10.0);
      Assert.True(new PrjSource(_srcDir).CanCorrectMic);
      PrjInfo info = createInfo();
      info.CorrectMic = correct;
      string wavDir = import(info);
      double expected = correct ? 10000 / Math.Pow(10, 10.0 * Project.MIC_SOFTENING / 20) : 10000;
      foreach (string wav in Directory.GetFiles(wavDir, "*.wav"))
      {
        short[] s = samples(wav);
        Assert.InRange(s[0], expected - 3, expected + 3);
        Assert.InRange(s[s.Length / 2], expected - 3, expected + 3);
      }
      Assert.Equal(5 * 48000, samples(Path.Combine(wavDir, "20250510_230050_000.wav")).Length, 2.0);
      Assert.Equal(10000, samples(Path.Combine(srcWavDir, WAV1))[0]);

      // must not be applied twice, also not if the result is imported again
      string prjDir = Path.Combine(_dstDir, info.Name);
      Assert.Equal(!correct, new PrjSource(prjDir).CanCorrectMic);
      info.SrcDir = prjDir;
      info.DstDir = Path.Combine(_dstDir, "2nd");
      info.CorrectMic = true;
      short[] result = samples(Path.Combine(import(info), WAV1));
      expected = 10000 / Math.Pow(10, 10.0 * Project.MIC_SOFTENING / 20);
      Assert.InRange(result[result.Length / 2], expected - 3, expected + 3);
    }

    // amplification of loud recordings: limit the signal
    [Theory]
    [InlineData(20000, 32767)]
    [InlineData(-20000, -32768)]
    public void correctMicrophoneOfLoudRecording(short value, short expected)
    {
      createSrcProject(false, -20.0, value);
      PrjInfo info = createInfo();
      info.CorrectMic = true;
      short[] result = samples(Path.Combine(import(info), WAV1));
      Assert.Equal(expected, result[result.Length / 2]);
    }

    [Fact]
    public void correctMicrophoneWithoutInformation()
    {
      createSrcProject(false);
      Assert.False(new PrjSource(_srcDir).CanCorrectMic);
      PrjInfo info = createInfo();
      info.CorrectMic = true;
      string wavDir = import(info);
      Assert.Equal(10000, samples(Path.Combine(wavDir, WAV1))[100]);
      Assert.False(Directory.Exists(Path.Combine(_dstDir, info.Name, AppParams.DIR_ORIG)));
    }

    [Fact]
    public void positionIsChecked()
    {
      createSrcProject(false);
      PrjInfo info = createInfo();
      Assert.True(PrjSource.check(info, "", "", out _));
      info.OverwriteLocation = true;
      Assert.False(PrjSource.check(info, "", "", out _));
      Assert.True(PrjSource.check(info, "49.5", "8.5", out _));
      Assert.Equal(49.5, info.Latitude);
      info.LocSourceGpx = true;
      Assert.False(PrjSource.check(info, "49.5", "8.5", out _));
    }
  }
}
