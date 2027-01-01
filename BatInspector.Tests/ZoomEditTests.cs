using System.IO;
using BatInspector;
using libScripter;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// editing of recordings in the zoom view
  /// </summary>
  public class ZoomEditTests : IClassFixture<AppFixture>, IDisposable
  {
    const string WAV = "20220906_0005.wav";    // contains 10 calls, duration 3.0016 s
    const double DURATION = 3.0016;

    readonly string _prjDir;
    readonly string _wav;
    readonly string _report;
    readonly Project _prj;

    public ZoomEditTests(AppFixture app)
    {
      _prjDir = app.createTempDir();
      string wavDir = Path.Combine(_prjDir, AppParams.DIR_WAVS);
      Directory.CreateDirectory(wavDir);
      _wav = Path.Combine(wavDir, WAV);
      File.Copy(TestFiles.get("srcwav", WAV), _wav);
      // work with a copy, because read() may add missing columns to the file
      _report = Path.Combine(_prjDir, "report.csv");
      File.Copy(TestFiles.get("20220906", "report_BatDetect2_GermanBats.pth.tar.csv"), _report);
      _prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length, AppParams.DIR_WAVS);
      _prj.fillFromDirectory(new DirectoryInfo(_prjDir), AppParams.DIR_WAVS, "", "");
    }

    public void Dispose()
    {
      UserQuestion.clearCmdLineAnswers();
      UserQuestion.Dialog = null;
    }

    static ZoomView createZoom(string wavName)
    {
      ZoomView zoom = new ZoomView(new ColorTable(), new ProcessRunner(), new ModelState());
      zoom.initWaterfallDiagram(wavName, enMetaData.AUTO);
      zoom.RulerDataT.setRange(0, zoom.Waterfall.Duration);
      return zoom;
    }

    Analysis readReport()
    {
      Analysis analysis = new Analysis(false, enModel.BAT_DETECT2);
      analysis.read(_report, App.Model.DefaultModelParams, enMetaData.XML);
      return analysis;
    }

    ZoomView openRecording()
    {
      ZoomView zoom = createZoom(_wav);
      AnalysisFile? file = readReport().find(WAV);
      Assert.NotNull(file);
      Assert.Equal(10, file!.Calls.Count);
      Assert.InRange(zoom.Waterfall.Duration, DURATION - 0.0001, DURATION + 0.0001);
      zoom.Analysis = file;
      return zoom;
    }

    // add the same calls for two other recordings before and behind this one
    void addOtherRecordings()
    {
      readReport();        // adds missing columns
      string[] lines = File.ReadAllLines(_report);
      string[] calls = lines.Skip(1).ToArray();
      File.WriteAllLines(_report, lines.Take(1).Concat(calls.Select(l => l.Replace(WAV, "20220906_0001.wav")))
                                       .Concat(calls).Concat(calls.Select(l => l.Replace(WAV, "20220906_0009.wav"))));
    }

    static void select(ZoomView zoom, double t1, double t2)
    {
      zoom.Cursor1.set(t1, 20, true);
      zoom.Cursor2.set(t2, 60, true);
    }

    static double wavDuration(string name)
    {
      WavFile wav = new WavFile();
      Assert.Equal(0, wav.readFile(name));
      return (double)wav.AudioSamples.Length / wav.FormatChunk.Frequency;
    }

    // original data: call 1: start 0.271 s, 12.3 ms; call 2: start 0.493 s, 12.1 ms (index starts with 0)
    [Theory]
    [InlineData(0.30, 0.40, 10, 0.271, 12.3, 0.393)]    // between two calls
    [InlineData(0.40, 0.30, 10, 0.271, 12.3, 0.393)]    // cursor 1 is on the right side
    [InlineData(0.25, 0.30, 9, 0.443, 12.1, 0.645)]     // a complete call, the next one takes its place
    [InlineData(0.30, 0.25, 9, 0.443, 12.1, 0.645)]
    [InlineData(0.275, 0.30, 10, 0.271, 4, 0.468)]      // end of a call
    [InlineData(0.25, 0.275, 10, 0.25, 8.3, 0.468)]     // begin of a call
    [InlineData(0.272, 0.277, 10, 0.271, 7.3, 0.488)]   // middle of a call
    public void cutOut(double t1, double t2, int callCnt, double start1, double len1, double start2)
    {
      ZoomView zoom = openRecording();
      select(zoom, t1, t2);
      Assert.Equal(callCnt < 10 ? enCutResult.CALLS_REMOVED : enCutResult.DONE, zoom.cutOut(_prj));

      // same result in memory and in the saved report
      foreach (AnalysisFile file in new AnalysisFile[] { zoom.Analysis, readReport().find(WAV)! })
      {
        Assert.Equal(callCnt, file.Calls.Count);
        Assert.Equal(0.058, file.Calls[0].getDouble(Cols.START_TIME), 6);
        Assert.Equal(start1, file.Calls[1].getDouble(Cols.START_TIME), 6);
        Assert.Equal(len1, file.Calls[1].getDouble(Cols.DURATION), 6);
        Assert.Equal(start2, file.Calls[2].getDouble(Cols.START_TIME), 6);
        for (int i = 0; i < callCnt; i++)
          Assert.Equal(i + 1, file.Calls[i].getInt(Cols.NR));
      }

      double expected = DURATION - Math.Abs(t2 - t1);
      Assert.InRange(zoom.Waterfall.Duration, expected - 0.0001, expected + 0.0001);
      Assert.InRange(wavDuration(_wav), expected - 0.0001, expected + 0.0001);
      // still the complete recording is displayed
      Assert.Equal(zoom.Waterfall.Duration, zoom.RulerDataT.Max, 3);
    }

    [Theory]
    [InlineData(2.8, 2.9, 9)]    // last call
    [InlineData(2.3, 2.9, 8)]    // the last two calls
    public void cutOutLastCall(double t1, double t2, int callCnt)
    {
      ZoomView zoom = openRecording();
      select(zoom, t1, t2);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      Assert.Equal(callCnt, zoom.Analysis.Calls.Count);
      Assert.Equal(callCnt, readReport().find(WAV)!.Calls.Count);
      Assert.InRange(wavDuration(_wav), DURATION - t2 + t1 - 0.0001, DURATION - t2 + t1 + 0.0001);
    }

    // the recording would disappear from the project: it is not changed, but deleted if the user agrees
    [Theory]
    [InlineData(true, enCutResult.DELETE_FILE)]
    [InlineData(false, enCutResult.CANCELLED)]
    public void cutOutAllCallsOfProjectFile(bool answer, enCutResult expected)
    {
      byte[] original = File.ReadAllBytes(_wav);
      UserQuestion.setCmdLineAnswer(enQuestion.DELETE_WITHOUT_CALLS, answer);
      ZoomView zoom = openRecording();
      select(zoom, 2.9, 0.01);
      Assert.Equal(expected, zoom.cutOut(_prj));
      Assert.Equal(original, File.ReadAllBytes(_wav));
      Assert.Equal(10, zoom.Analysis.Calls.Count);
      Assert.Equal(10, readReport().find(WAV)!.Calls.Count);
      Assert.False(Directory.Exists(Path.Combine(_prjDir, AppParams.DIR_ORIG)));
    }

    // recording is not part of the opened project: no question. Recordings without calls are not contained in a report
    [Fact]
    public void cutOutAllCalls()
    {
      UserQuestion.setCmdLineAnswer(enQuestion.DELETE_WITHOUT_CALLS, true);
      int cnt = readReport().Files.Count;
      ZoomView zoom = openRecording();
      select(zoom, 0.01, 2.9);
      Project other = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length, AppParams.DIR_WAVS);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(other));
      Assert.Empty(zoom.Analysis.Calls);
      Analysis report = readReport();
      Assert.Null(report.find(WAV));
      Assert.Equal(cnt - 1, report.Files.Count);
    }

    // calls of other recordings must not be affected
    [Fact]
    public void cutOutDoesNotChangeOtherFiles()
    {
      static List<string> others(Analysis a)
      {
        return a.Files.Where(f => f.Name != WAV).SelectMany(f => f.Calls.Select(c =>
                 $"{f.Name} {c.getInt(Cols.NR)} {c.getString(Cols.START_TIME)} {c.getString(Cols.DURATION)}")).ToList();
      }
      addOtherRecordings();
      List<string> expected = others(readReport());
      Assert.Equal(20, expected.Count);
      ZoomView zoom = openRecording();
      select(zoom, 0.25, 0.30);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      Assert.Equal(expected, others(readReport()));
    }

    [Fact]
    public void originalIsKept()
    {
      byte[] original = File.ReadAllBytes(_wav);
      ZoomView zoom = openRecording();
      select(zoom, 0.25, 0.30);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      select(zoom, 0.05, 0.10);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      // the second change must not replace the backup
      string dir = Path.Combine(_prjDir, AppParams.DIR_ORIG);
      Assert.Equal(original, File.ReadAllBytes(Path.Combine(dir, WAV)));
      Csv csv = new Csv();
      csv.read(Path.Combine(dir, Path.ChangeExtension(WAV, ".csv")), ";", true);
      Assert.Equal(11, csv.RowCnt);
    }

    // ---------- undo ----------

    // all files of the project except of its project file and the backup created by class Csv
    Dictionary<string, string> projectFiles()
    {
      return Directory.GetFiles(_prjDir, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(AppParams.EXT_BATSPY) && !f.EndsWith(".bak"))
                      .ToDictionary(f => f, f => Convert.ToBase64String(File.ReadAllBytes(f)));
    }

    [Theory]
    [InlineData(0.25, 0.30)]    // a complete call
    [InlineData(0.275, 0.30)]   // a part of a call
    [InlineData(0.30, 0.40)]
    public void undoRestoresFiles(double t1, double t2)
    {
      addOtherRecordings();
      _prj.Analysis.read(_report, App.Model.DefaultModelParams, enMetaData.XML);
      Dictionary<string, string> expected = projectFiles();
      ZoomView zoom = openRecording();
      zoom.Analysis = _prj.Analysis.find(WAV)!;
      Assert.False(zoom.undoChanges(_prj, out _));       // nothing changed yet

      zoom.normalize();
      zoom.saveChanges(_prj);
      select(zoom, t1, t2);
      zoom.cutOut(_prj);
      select(zoom, 1, 2);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      Assert.True(zoom.undoChanges(_prj, out bool callsChanged));
      Assert.True(callsChanged);
      Assert.Equal(expected, projectFiles());
      Assert.InRange(zoom.Waterfall.Duration, DURATION - 0.0001, DURATION + 0.0001);
      Assert.False(zoom.undoChanges(_prj, out _));
    }

    // also if the recording isn't contained in the report any more or another project was opened
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void undoRestoresRemovedRecording(bool sameProject)
    {
      addOtherRecordings();
      string[] expected = File.ReadAllLines(_report);
      Project other = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length, AppParams.DIR_WAVS);
      if (sameProject)
        other.Analysis.read(_report, App.Model.DefaultModelParams, enMetaData.XML);
      ZoomView zoom = openRecording();
      if (sameProject)
        zoom.Analysis = other.Analysis.find(WAV)!;
      select(zoom, 0.01, 2.9);
      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(other));
      Assert.Equal(expected.Length - 10, File.ReadAllLines(_report).Length);
      if (sameProject)
        other.Analysis.read(_report, App.Model.DefaultModelParams, enMetaData.XML);
      Assert.True(zoom.undoChanges(other, out bool callsChanged));
      Assert.Equal(sameProject, callsChanged);
      Assert.Equal(expected, File.ReadAllLines(_report));
    }

    // a backup of an earlier session contains the real original
    [Fact]
    public void undoKeepsOlderBackup()
    {
      string backup = Path.Combine(_prjDir, AppParams.DIR_ORIG, WAV);
      Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
      File.WriteAllText(backup, "old");
      byte[] original = File.ReadAllBytes(_wav);
      ZoomView zoom = openRecording();
      zoom.normalize();
      zoom.saveChanges(_prj);
      Assert.NotEqual(original, File.ReadAllBytes(_wav));
      Assert.True(zoom.undoChanges(_prj, out bool callsChanged));
      Assert.False(callsChanged);
      Assert.Equal(original, File.ReadAllBytes(_wav));
      Assert.Equal("old", File.ReadAllText(backup));
    }

    class TestDialog : IUserDialog
    {
      public int Errors { get; private set; }
      public bool ask(UserQuestion question) { return false; }
      public void showError(string text) { Errors++; }
    }

    // recording and report must not differ afterwards
    [Fact]
    public void nothingIsChangedIfReportIsLocked()
    {
      TestDialog dlg = new TestDialog();
      UserQuestion.Dialog = dlg;
      byte[] original = File.ReadAllBytes(_wav);
      ZoomView zoom = openRecording();
      select(zoom, 0.25, 0.30);
      using (new FileStream(_report, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        Assert.Equal(enCutResult.CANCELLED, zoom.cutOut(_prj));
      Assert.Equal(1, dlg.Errors);
      Assert.Equal(original, File.ReadAllBytes(_wav));

      Assert.Equal(enCutResult.CALLS_REMOVED, zoom.cutOut(_prj));
      byte[] changed = File.ReadAllBytes(_wav);
      using (new FileStream(_report, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        Assert.False(zoom.undoChanges(_prj, out _));
      Assert.Equal(2, dlg.Errors);
      Assert.Equal(changed, File.ReadAllBytes(_wav));
      Assert.True(zoom.undoChanges(_prj, out _));         // now it is possible
      Assert.Equal(original, File.ReadAllBytes(_wav));
    }

    // ---------- Guano ----------

    string createGuanoFile()
    {
      string name = Path.Combine(_prjDir, "guano.wav");
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 95999, Enumerable.Range(0, 96000).Select(i => (short)(i % 1000)).ToArray());
      wav.saveFileAs(name);
      GuanoHelper.append(name, GUANO);
      return name;
    }

    const string GUANO = "GUANO|Version:1.0\nTimestamp:2022-09-06T21:00:00.000+02:00\nLength:2\nLoc Position:49.1 8.1\nMy|Field:abc\n";

    [Fact]
    public void guanoIsKept()
    {
      string name = createGuanoFile();
      ZoomView zoom = createZoom(name);
      zoom.normalize();
      zoom.saveChanges(null);
      Assert.Equal(GUANO, GuanoHelper.read(name));

      select(zoom, 0.5, 1);
      Assert.Equal(enCutResult.DONE, zoom.cutOut(_prj));
      Assert.Equal(GUANO.Replace("Length:2\n", "Length:1.5\n"), GuanoHelper.read(name));

      zoom.RulerDataT.setRange(1, 1.25);
      string part = Path.Combine(_prjDir, "part.wav");
      zoom.saveDisplayedPart(part);
      Assert.Equal(GUANO.Replace("Length:2\n", "Length:0.25\n").Replace("21:00:00", "21:00:01"), GuanoHelper.read(part));
    }

    // ---------- noise reduction ----------

    // result of the external tool, it doesn't contain Guano data
    static void createToolResult()
    {
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 95999, new short[96000]);
      Assert.Equal(0, wav.saveFileAs(Path.Combine(AppParams.AppParamsPath, "temp2.wav")));
    }

    static int maxSample(string name)
    {
      WavFile wav = new WavFile();
      Assert.Equal(0, wav.readFile(name));
      return wav.AudioSamples.Max(s => (int)s);
    }

    [Fact]
    public void noiseReductionIsSaved()
    {
      string name = createGuanoFile();
      byte[] original = File.ReadAllBytes(name);
      ZoomView zoom = createZoom(name);
      createToolResult();
      zoom.finishNoiseReduction(zoom.Waterfall, _prj);
      Assert.True(zoom.RefreshZoomImg);
      Assert.Equal(0, maxSample(name));
      Assert.Equal(GUANO, GuanoHelper.read(name));
      Assert.Equal(original, File.ReadAllBytes(Path.Combine(_prjDir, AppParams.DIR_ORIG, "guano.wav")));
      Assert.False(File.Exists(Path.Combine(AppParams.AppParamsPath, "temp2.wav")));
      Assert.True(zoom.undoChanges(_prj, out _));
      Assert.Equal(original, File.ReadAllBytes(name));
    }

    // tool failed or another recording was opened in the meantime
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void noiseReductionIsNotSaved(bool otherFile)
    {
      string name = createGuanoFile();
      byte[] original = File.ReadAllBytes(name);
      byte[] originalOther = File.ReadAllBytes(_wav);
      ZoomView zoom = createZoom(name);
      Waterfall wf = zoom.Waterfall;
      if (otherFile)
      {
        createToolResult();
        zoom.initWaterfallDiagram(_wav, enMetaData.AUTO);
      }
      zoom.finishNoiseReduction(wf, _prj);
      Assert.Equal(original, File.ReadAllBytes(name));
      Assert.Equal(originalOther, File.ReadAllBytes(_wav));
      Assert.False(zoom.undoChanges(_prj, out _));
    }

    // neither project nor query is open or no range is selected
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void editIsNotPossible(bool withPrj, bool withRange)
    {
      byte[] original = File.ReadAllBytes(_wav);
      ZoomView zoom = openRecording();
      select(zoom, 0.25, 0.30);
      if (!withRange)
        zoom.Cursor2.hide();
      Assert.Equal(withRange, zoom.IsRangeSelected);
      Assert.Equal(enCutResult.NOT_POSSIBLE, zoom.cutOut(withPrj ? _prj : null));
      Assert.False(zoom.bandpass(withPrj ? _prj : null));
      Assert.Equal(10, zoom.Analysis.Calls.Count);
      Assert.Equal(original, File.ReadAllBytes(_wav));
      Assert.False(Directory.Exists(Path.Combine(_prjDir, AppParams.DIR_ORIG)));
    }

    [Fact]
    public void selectedRange()
    {
      ZoomView zoom = createZoom("");
      zoom.Cursor1.set(2, 30, true);
      Assert.False(zoom.IsRangeSelected);
      zoom.Cursor2.set(1, 50, true);
      Assert.True(zoom.IsRangeSelected);
      Assert.Equal(new double[] { 1, 2, 30, 50 }, new double[] { zoom.TimeMin, zoom.TimeMax, zoom.FreqMin, zoom.FreqMax });
    }

    // the directory is also used to restore the original files of a project
    [Theory]
    [InlineData("prj/Records", "Records", "prj/orig")]
    [InlineData("Records/prj/Records", "Records", "Records/prj/orig")]
    [InlineData("prj", "", "prj/orig")]
    [InlineData("other", "Records", "other/orig")]     // single file while a project is open
    public void backupDirectory(string dir, string wavSubDir, string expected)
    {
      static string path(string root, string sub)
      {
        return Path.Combine(root, Path.Combine(sub.Split('/')));
      }
      string wav = Path.Combine(path(_prjDir, dir), "x.wav");
      Assert.Equal(path(_prjDir, expected), ZoomView.getDestPathForOriginal(wav, wavSubDir));
    }

    // single file without project, e.g. normalized
    [Fact]
    public void singleFileIsSavedWithBackup()
    {
      string wav = Path.Combine(_prjDir, "single.wav");
      File.Copy(_wav, wav);
      byte[] original = File.ReadAllBytes(wav);
      foreach (PrjBase? prj in new PrjBase?[] { null, _prj })
      {
        ZoomView zoom = createZoom(wav);
        zoom.normalize();
        zoom.saveChanges(prj);
        Assert.NotEqual(original, File.ReadAllBytes(wav));
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(_prjDir, AppParams.DIR_ORIG, "single.wav")));
      }
    }

    [Theory]
    [InlineData(0, "PPIP", "20220906_0005_Call_1_PPIP.wav")]
    [InlineData(9, "?", "20220906_0005_Call_10.wav")]
    [InlineData(10, "PPIP", "")]
    [InlineData(-1, "PPIP", "")]
    public void callFileName(int idx, string species, string expected)
    {
      ZoomView zoom = openRecording();
      zoom.SelectedCallIdx = idx;
      foreach (AnalysisCall call in zoom.Analysis.Calls)
        call.setString(Cols.SPECIES_MAN, species);
      Assert.Equal(expected, zoom.getCallFileName());
    }

    [Theory]
    [InlineData(0.25, 0.30, 0.05)]
    [InlineData(0, DURATION, DURATION)]
    public void displayedPart(double tMin, double tMax, double expected)
    {
      ZoomView zoom = openRecording();
      zoom.RulerDataT.setRange(tMin, tMax);
      string name = Path.Combine(_prjDir, "part.wav");
      zoom.saveDisplayedPart(name);
      Assert.InRange(wavDuration(name), expected - 0.0001, expected + 0.0001);
    }
  }
}
