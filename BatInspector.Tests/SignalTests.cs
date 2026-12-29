using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  public class SignalTests : IClassFixture<AppFixture>
  {
    public SignalTests(AppFixture app)
    {
    }

    [Fact]
    public void effectiveVoltage()
    {
      WavFile w = new WavFile();
      // the offset is removed by default
      w.createSineWave(1000, 384000, 0.5, 0.2);
      Assert.InRange(w.calcEffVoltage(), Math.Sqrt(2) / 4 - 0.0001, Math.Sqrt(2) / 4 + 0.0001);
      // only offset
      w.createSineWave(1000, 384000, 0, 0.2);
      Assert.InRange(w.calcEffVoltage(0, 1, false), 0.2 - 0.0001, 0.2 + 0.0001);
    }

    [Fact]
    public void removeSection()
    {
      SoundEdit s = new SoundEdit(1, 100);
      double[] samples = new double[100];
      for (int i = 0; i < samples.Length; i++)
        samples[i] = 0.01 * i;
      s.copySamples(samples);
      s.removeSection(10, 20);
      Assert.Equal(90, s.Samples.Length);
      Assert.Equal(0.09, s.Samples[9], 9);
      Assert.Equal(0.20, s.Samples[10], 9);
      Assert.Equal(0.21, s.Samples[11], 9);
      Assert.Equal(0.99, s.Samples[89], 9);
    }

    [Theory]
    [InlineData(0, 15.9)]   // loud call
    [InlineData(9, 2.75)]   // quiet call
    public void signalToNoiseRatio(int callIdx, double expected)
    {
      const string WAV = "20220906_0005.wav";
      Analysis analysis = new Analysis(false, enModel.BAT_DETECT2);
      analysis.read(TestFiles.get("20220906", "report_BatDetect2_GermanBats.pth.tar.csv"),
                    App.Model.DefaultModelParams, enMetaData.XML);
      AnalysisFile? file = analysis.find(WAV);
      Assert.NotNull(file);
      Assert.Equal(10, file!.Calls.Count);

      WavFile wav = new WavFile();
      Assert.Equal(0, wav.readFile(TestFiles.get("srcwav", WAV)));
      double tStart = file.Calls[callIdx].getDouble(Cols.START_TIME);
      double tEnd = tStart + file.Calls[callIdx].getDouble(Cols.DURATION) / 1000;
      Assert.InRange(wav.calcSnr(tStart, tEnd), expected - 0.1, expected + 0.1);
    }

    [Theory]
    [InlineData(1000, 0.0042050292665746867)]
    [InlineData(10000, 0.19325955269665906)]
    [InlineData(100000, 2.6666182395460405)]
    public void airAbsorption(double freq, double expected)
    {
      Assert.InRange(AirAbsorbtion.damping(freq, 288, 50), expected - 1e-8, expected + 1e-8);
    }
  }
}
