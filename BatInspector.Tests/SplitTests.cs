using System.IO;
using System.Text;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// tests for the script commands SplitWavFile and SplitJsonAnnotation
  /// </summary>
  public class SplitTests : IDisposable
  {
    const int SAMPLE_RATE = 48000;
    readonly string _dir = Directory.CreateTempSubdirectory("BatInspectorTest").FullName;

    public void Dispose()
    {
      Directory.Delete(_dir, true);
    }

    string[] getFiles(string pattern)
    {
      return Directory.GetFiles(_dir, pattern).OrderBy(f => f).ToArray();
    }

    string createWav(double length, out short[] samples)
    {
      samples = new short[(int)Math.Round(length * SAMPLE_RATE)];
      for (int i = 0; i < samples.Length; i++)
        samples[i] = (short)(i % 30011);
      WavFile wav = new WavFile();
      wav.createFile(SAMPLE_RATE, 0, samples.Length - 1, samples);
      string name = Path.Combine(_dir, "rec.wav");
      Assert.Equal(0, wav.saveFileAs(name));
      return name;
    }

    [Theory]
    [InlineData(3, new double[] { 3 })]
    [InlineData(5, new double[] { 5 })]
    [InlineData(10.9, new double[] { 5, 5, 0.9 })]
    [InlineData(20, new double[] { 5, 5, 5, 5 })]     // no empty file at the end
    [InlineData(10.005, new double[] { 5, 5.005 })]   // no tiny file for the last few samples
    public void splitWav(double length, double[] expected)
    {
      string name = createWav(length, out short[] samples);
      Assert.Equal(0, WavFile.splitWav(name, 5, true));

      Assert.False(File.Exists(name));
      string[] files = getFiles("rec_*.wav");
      Assert.Equal(expected.Length, files.Length);
      List<short> allSamples = new List<short>();
      for (int i = 0; i < files.Length; i++)
      {
        Assert.Equal($"rec_{i:000}.wav", Path.GetFileName(files[i]));
        WavFile part = new WavFile();
        Assert.Equal(0, part.readFile(files[i]));
        Assert.Equal(expected[i], (double)part.AudioSamples.Length / SAMPLE_RATE, 6);
        allSamples.AddRange(part.AudioSamples);
      }
      Assert.Equal(samples, allSamples.ToArray());
    }

    [Fact]
    public void originalIsKeptIfRequested()
    {
      string name = createWav(6, out _);
      Assert.Equal(0, WavFile.splitWav(name, 5, false));
      Assert.True(File.Exists(name));
      Assert.Equal(2, getFiles("rec_*.wav").Length);
    }

    [Fact]
    public void originalIsKeptInCaseOfError()
    {
      string name = createWav(6, out _);
      Assert.NotEqual(0, WavFile.splitWav(name, 0, true));   // invalid length
      Assert.True(File.Exists(name));

      string broken = Path.Combine(_dir, "broken.wav");
      File.WriteAllText(broken, "RIFF");
      Assert.NotEqual(0, WavFile.splitWav(broken, 5, true));
      Assert.True(File.Exists(broken));
    }

    [Fact]
    public void annotationIsKeptIfLengthIsInvalid()
    {
      string name = Path.Combine(_dir, "rec.wav.json");
      new Bd2AnnFile { duration = 6, Annatations = new Bd2Annatation[0] }.saveAs(name);
      Bd2AnnFile.splitAnnotation(name, 0, true);
      Assert.True(File.Exists(name));
      Assert.Single(getFiles("*.json"));
    }

    [Theory]
    [InlineData(3, 1, 3)]
    [InlineData(10.9, 3, 0.9)]
    [InlineData(20, 4, 5)]
    [InlineData(20.0001, 4, 5)]   // rounded duration in the annotation file
    public void splitAnnotation(double length, int expectedCnt, double lastDuration)
    {
      string name = Path.Combine(_dir, "rec.wav.json");
      Bd2AnnFile ann = new Bd2AnnFile { duration = length };
      ann.Annatations = new Bd2Annatation[]
      {
        new Bd2Annatation { Class = "Ppip", Event = "Echolocation", start_time = 1, end_time = 1.01 }
      };
      ann.saveAs(name);
      Bd2AnnFile.splitAnnotation(name, 5, true);

      string[] files = getFiles("rec_*.wav.json");
      Assert.Equal(expectedCnt, files.Length);
      Bd2AnnFile? first = Bd2AnnFile.loadFrom(files[0], false);
      Assert.NotNull(first);
      Assert.True(first!.Annatations.Length == 1);
      Bd2AnnFile? last = Bd2AnnFile.loadFrom(files[expectedCnt - 1], false);
      Assert.NotNull(last);
      Assert.Equal(lastDuration, last!.duration, 6);
    }

    [Fact]
    public void idOfSplitAnnotationsIsNameOfWavFile()
    {
      string name = Path.Combine(_dir, "rec.wav.json");
      new Bd2AnnFile { duration = 6, Annatations = new Bd2Annatation[0] }.saveAs(name);
      Bd2AnnFile.splitAnnotation(name, 5, true);
      string[] files = getFiles("rec_*.wav.json");
      Assert.Equal(2, files.Length);
      Assert.Equal("rec_000.wav", Bd2AnnFile.loadFrom(files[0], false)!.id);
      Assert.Equal("rec_001.wav", Bd2AnnFile.loadFrom(files[1], false)!.id);
    }

    [Theory]
    [InlineData("Timestamp:2026-07-08T23:59:57", "Timestamp:2026-07-09T00:00:02")]
    [InlineData("Timestamp: 2026-07-10T21:30:01+02:00", "Timestamp:2026-07-10T21:30:06+02:00")]
    [InlineData("Timestamp:2026-07-10 21:30:01.250Z", "Timestamp:2026-07-10 21:30:06.250Z")]
    public void guanoDataIsAdaptedToPart(string timestamp, string expected)
    {
      string name = createWav(6, out _);
      string head = "GUANO|Version:1.0\nMake:Müller\nFirmware Version:BatSpy (1.2)\n";
      string tail = "\nLoc Position:49.753761 8.632492\nXYZ|Unknown Field:a, b\n";
      GuanoHelper.append(name, head + timestamp + "\nLength:6" + tail);

      Assert.Equal(0, WavFile.splitWav(name, 5, true));
      Assert.Equal(head + timestamp.Replace(": ", ":") + "\nLength:5" + tail, GuanoHelper.read(Path.Combine(_dir, "rec_000.wav")));
      Assert.Equal(head + expected + "\nLength:1" + tail, GuanoHelper.read(Path.Combine(_dir, "rec_001.wav")));
    }

    [Fact]
    public void unknownGuanoTimestampRemainsUnchanged()
    {
      string name = createWav(6, out _);
      GuanoHelper.append(name, "GUANO|Version:1.0\nTimestamp:unknown\nTE:1\n");
      Assert.Equal(0, WavFile.splitWav(name, 5, true));
      Assert.Equal("GUANO|Version:1.0\nTimestamp:unknown\nTE:1\n", GuanoHelper.read(Path.Combine(_dir, "rec_001.wav")));
    }
  }

  /// <summary>
  /// access to the raw Guano text, independent of the tested classes
  /// </summary>
  internal static class GuanoHelper
  {
    public static void append(string wavName, string text)
    {
      byte[] data = Encoding.UTF8.GetBytes(text);
      List<byte> file = new List<byte>(File.ReadAllBytes(wavName));
      file.AddRange(Encoding.ASCII.GetBytes("guan"));
      file.AddRange(BitConverter.GetBytes((uint)data.Length));
      file.AddRange(data);
      byte[] bytes = file.ToArray();
      BitConverter.GetBytes((uint)(bytes.Length - 8)).CopyTo(bytes, 4);
      File.WriteAllBytes(wavName, bytes);
    }

    public static string read(string wavName)
    {
      byte[] bytes = File.ReadAllBytes(wavName);
      int pos = 12;
      while (pos < bytes.Length - 8)
      {
        int size = (int)BitConverter.ToUInt32(bytes, pos + 4);
        if (Encoding.ASCII.GetString(bytes, pos, 4) == "guan")
          return Encoding.UTF8.GetString(bytes, pos + 8, size);
        pos += 8 + size;
      }
      return "";
    }
  }
}
