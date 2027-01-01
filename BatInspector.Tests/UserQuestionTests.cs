using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// questions of the program logic and their predefined answers
  /// </summary>
  public class UserQuestionTests : IClassFixture<AppFixture>, IDisposable
  {
    /// <summary> replaces the GUI </summary>
    class TestDialog : IUserDialog
    {
      public bool Answer { get; set; }
      public List<enQuestion> Asked { get; } = new List<enQuestion>();
      public List<string> Errors { get; } = new List<string>();
      public Action OnAsk { get; set; } = () => { };

      public bool ask(UserQuestion question)
      {
        Asked.Add(question.Id);
        OnAsk();
        return Answer;
      }

      public void showError(string text)
      {
        Errors.Add(text);
      }
    }

    readonly string _dir;
    readonly AppFixture _app;

    public UserQuestionTests(AppFixture app)
    {
      _app = app;
      _dir = app.createTempDir();
      reset();
    }

    public void Dispose()
    {
      reset();
    }

    static void reset()
    {
      UserQuestion.Dialog = null;
      UserQuestion.clearCmdLineAnswers();
    }

    string createScript(params string[] lines)
    {
      string name = Path.Combine(_dir, Path.GetRandomFileName() + ".scr");
      File.WriteAllLines(name, lines);
      return name;
    }

    static int run(string script)
    {
      return App.Model.Scripter.runScript(script, false, true);
    }

    // ---------- order of the sources ----------

    [Theory]
    [InlineData(enQuestion.USE_FILE_DATE, true)]
    [InlineData(enQuestion.DELETE_WITHOUT_CALLS, false)]
    [InlineData(enQuestion.REPLACE_INFO_FILES, false)]
    [InlineData(enQuestion.SKIP_MISSING_REPORT, true)]
    [InlineData(enQuestion.UPDATE_BAT_INFO, false)]
    [InlineData(enQuestion.UPDATE_BAT_REGIONS, false)]
    public void defaultAnswerWithoutGui(enQuestion question, bool expected)
    {
      Assert.Equal(expected, UserQuestion.ask(question));
    }

    [Fact]
    public void everyQuestionIsDefined()
    {
      TestDialog dlg = new TestDialog { Answer = true };
      UserQuestion.Dialog = dlg;
      foreach (enQuestion question in Enum.GetValues<enQuestion>())
      {
        Assert.True(UserQuestion.ask(question));
        Assert.Contains(question.ToString(), UserQuestion.getHelp());
      }
      Assert.Equal(Enum.GetValues<enQuestion>(), dlg.Asked);
    }

    [Theory]
    [InlineData("REPLACE_INFO_FILES=yes", true)]
    [InlineData("replace_info_files=TRUE", true)]
    [InlineData("REPLACE_INFO_FILES=1", true)]
    [InlineData("REPLACE_INFO_FILES=no", false)]
    [InlineData("REPLACE_INFO_FILES=0", false)]
    public void cmdLineAnswerIsPreferredToDialog(string option, bool expected)
    {
      TestDialog dlg = new TestDialog { Answer = !expected };
      UserQuestion.Dialog = dlg;
      Assert.True(CmdLine.readAnswers(new string[] { "--script", "x.scr", "--answer", option }, out string errText), errText);
      Assert.Equal(expected, UserQuestion.ask(enQuestion.REPLACE_INFO_FILES));
      Assert.Empty(dlg.Asked);
      // other questions are not affected
      UserQuestion.ask(enQuestion.USE_FILE_DATE);
      Assert.Equal(new enQuestion[] { enQuestion.USE_FILE_DATE }, dlg.Asked);
    }

    [Theory]
    [InlineData("--answer")]
    [InlineData("--answer", "REPLACE_INFO_FILES")]
    [InlineData("--answer", "REPLACE_INFO_FILES=maybe")]
    [InlineData("--answer", "UNKNOWN=yes")]
    [InlineData("--answer", "1=yes")]
    public void invalidCmdLineAnswer(params string[] options)
    {
      Assert.False(CmdLine.readAnswers(options, out string errText));
      Assert.NotEqual("", errText);
      // the script must not be started
      string file = Path.Combine(_dir, "result.txt");
      string script = createScript($"=(mkDir(\"{file.Replace('\\', '/')}\"))");
      Assert.Equal(1, CmdLine.main(new string[] { "--script", script }.Concat(options).ToArray()));
      Assert.False(Directory.Exists(file));
    }

    [Fact]
    public void errorIsShownInGui()
    {
      UserQuestion.showError("without GUI");   // only written to the log
      TestDialog dlg = new TestDialog();
      UserQuestion.Dialog = dlg;
      UserQuestion.showError("with GUI");
      Assert.Equal(new string[] { "with GUI" }, dlg.Errors);
    }

    // ---------- scripts ----------

    // the script asks nothing by itself, therefore the first progress message after setAnswer() is used
    static List<bool> askWhileRunning(string script, bool background)
    {
      List<bool> answers = new List<bool>();
      ScriptRunner? scr = null;
      libScripter.ProcessRunner proc = new libScripter.ProcessRunner();
      scr = new ScriptRunner(ref proc, "", percent =>
      {
        if (percent > 0)
          answers.Add(UserQuestion.ask(enQuestion.REPLACE_INFO_FILES));
      });
      scr.runScript(script, background, true);
      if (background)
      {
        // the calling thread must not be affected
        Assert.False(UserQuestion.setScriptAnswer(enQuestion.REPLACE_INFO_FILES, true));
        Assert.True(SpinWait.SpinUntil(() => !scr.IsBusy, 10000));
      }
      return answers;
    }

    [Theory]
    [InlineData("TRUE", true, false)]
    [InlineData("\"yes\"", true, false)]
    [InlineData("1", true, false)]
    [InlineData("FALSE", false, false)]
    [InlineData("\"no\"", false, false)]
    [InlineData("TRUE", true, true)]
    [InlineData("FALSE", false, true)]
    public void scriptAnswerIsPreferred(string answer, bool expected, bool background)
    {
      UserQuestion.setCmdLineAnswer(enQuestion.REPLACE_INFO_FILES, !expected);
      string script = createScript($"SET err =(setAnswer(\"REPLACE_INFO_FILES\", {answer}))", "SET a 1");
      List<bool> answers = askWhileRunning(script, background);
      Assert.NotEmpty(answers);
      Assert.All(answers, a => Assert.Equal(expected, a));
      // only valid while the script is running
      Assert.Equal(!expected, UserQuestion.ask(enQuestion.REPLACE_INFO_FILES));
    }

    [Fact]
    public void scriptAnswerIsNotUsedInNextScript()
    {
      List<bool> answers = new List<bool>();
      libScripter.ProcessRunner proc = new libScripter.ProcessRunner();
      ScriptRunner scr = new ScriptRunner(ref proc, "", percent => answers.Add(UserQuestion.ask(enQuestion.REPLACE_INFO_FILES)));
      scr.runScript(createScript("=(setAnswer(\"REPLACE_INFO_FILES\", TRUE))", "SET a 1"), false, true);
      Assert.True(answers.Last());
      answers.Clear();
      scr.runScript(createScript("SET a 1"), false, true);
      Assert.All(answers, a => Assert.False(a));
    }

    [Theory]
    [InlineData("\"REPLACE_INFO_FILES\", TRUE", true)]
    [InlineData("\"UNKNOWN\", TRUE", false)]
    [InlineData("\"REPLACE_INFO_FILES\", \"maybe\"", false)]
    [InlineData("\"REPLACE_INFO_FILES\"", false)]
    public void scriptIsInformedAboutErrors(string args, bool ok)
    {
      // the result of a function call without SET is stored in ERROR_LEVEL
      int res = run(createScript($"=(setAnswer({args}))"));
      Assert.Equal(ok, res == 0);
    }

    // ---------- command line ----------

    [Fact]
    public void cmdLineWaitsForScript()
    {
      string dir = Path.Combine(_dir, "created");
      string script = createScript("SET sum 0", "FOR i 0 2000", "  SET sum =(sum + 1)", "END",
                                   $"=(mkDir(\"{dir.Replace('\\', '/')}\"))");
      Assert.Equal(0, CmdLine.main(new string[] { "--script", script }));
      Assert.True(Directory.Exists(dir));
    }

    [Fact]
    public void cmdLineReturnsErrors()
    {
      Assert.Equal(1, CmdLine.main(new string[] { "--script" }));
      Assert.Equal(1, CmdLine.main(new string[] { "--script", Path.Combine(_dir, "missing.scr") }));
      Assert.Equal(3, CmdLine.main(new string[] { "--script", createScript("RET_VALUE 5") }));
    }

    // ---------- use of the answers ----------

    string createWav(string name)
    {
      string fullName = Path.Combine(_dir, name);
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 47999, new short[48000]);
      wav.saveFileAs(fullName);
      return fullName;
    }

    PrjInfo createInfo()
    {
      return new PrjInfo
      {
        Name = "Test",
        SrcDir = _dir,
        DstDir = _app.createTempDir(),
        MaxFileLenSec = 5,
        MaxFileCnt = 30,
        Latitude = 49.123,
        Longitude = 8.123,
        StartTime = new DateTime(2000, 1, 1),
        EndTime = new DateTime(2100, 1, 1),
        WavSubDir = AppParams.DIR_WAVS
      };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void fileWithoutTimeInName(bool useFileDate)
    {
      createWav("notime.wav");
      UserQuestion.setCmdLineAnswer(enQuestion.USE_FILE_DATE, useFileDate);
      PrjInfo info = createInfo();
      Assert.Equal(useFileDate, Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]));
      Assert.Equal(useFileDate, Directory.Exists(Path.Combine(info.DstDir, "Test")));
    }

    // the info window "Importing project..." must not be shown before the question is answered
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void importMessageIsSetAfterQuestion(bool answer)
    {
      createWav("notime.wav");
      TestDialog dlg = new TestDialog { Answer = answer };
      dlg.OnAsk = () => Assert.Null(App.Model.Status.Msg);
      UserQuestion.Dialog = dlg;
      App.Model.Status.Msg = null;
      App.Model.Status.State = enAppState.IMPORT_PRJ;
      try
      {
        Assert.Equal(answer, Project.createPrjFromWavs(createInfo(), App.Model.DefaultModelParams[0]));
        Assert.Equal(new enQuestion[] { enQuestion.USE_FILE_DATE }, dlg.Asked);
        Assert.Equal(answer, App.Model.Status.Msg != null);
      }
      finally
      {
        App.Model.Status.Msg = null;
        App.Model.Status.State = enAppState.IDLE;
      }
    }

    [Theory]
    [InlineData("TE:10", 10)]
    [InlineData("TE: 10.0\r", 10)]
    [InlineData("TE:1", 1)]
    [InlineData("TE:0", 1)]
    [InlineData("TE:", 1)]
    [InlineData("Note:TE:10", 1)]
    [InlineData("", 1)]
    public void readTimeExpansion(string field, double expected)
    {
      string wav = createWav("20250510_225950.wav");
      Assert.Equal(1, Guano.readTimeExpansion(wav));     // no Guano data at all
      GuanoHelper.append(wav, $"GUANO|Version:1.0\n{field}\nSamplerate:384000\n");
      Assert.Equal(expected, Guano.readTimeExpansion(wav));
      Assert.Equal(1, Guano.readTimeExpansion(Path.Combine(_dir, "missing.wav")));
    }

    // only one message for all files, no question. Nothing is copied or removed
    [Theory]
    [InlineData(false, "20250510_225950.wav")]
    [InlineData(false, "notime.wav")]
    [InlineData(true, "20250510_225950.wav")]
    public void timeExpandedIsNotImported(bool isProjectFolder, string firstFile)
    {
      TestDialog dlg = new TestDialog { Answer = true };
      PrjInfo info = createInfo();
      info.RemoveSource = true;
      info.IsProjectFolder = isProjectFolder;
      if (isProjectFolder)
        Directory.CreateDirectory(Path.Combine(_dir, AppParams.DIR_WAVS));
      string sub = isProjectFolder ? AppParams.DIR_WAVS : "";
      string[] wavs = { firstFile, "20250510_230050.wav", "20250510_230150.wav" };
      for (int i = 0; i < wavs.Length; i++)
      {
        wavs[i] = createWav(Path.Combine(sub, wavs[i]));
        if (i > 0)
          GuanoHelper.append(wavs[i], "GUANO|Version:1.0\nTE:10\n");
      }
      if (isProjectFolder)
      {
        Project prj = new Project(false, App.Model.DefaultModelParams[0], App.Model.DefaultModelParams.Length);
        prj.fillFromDirectory(new DirectoryInfo(_dir), AppParams.DIR_WAVS, "", "");
        prj.writePrjFile();
      }

      UserQuestion.Dialog = dlg;
      App.Model.Status.Msg = null;
      App.Model.Status.State = enAppState.IMPORT_PRJ;
      try
      {
        bool ok = isProjectFolder ? Project.copyFromBatspy(info, App.Model.DefaultModelParams[0]) :
                                    Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]);
        Assert.False(ok);
        Assert.Empty(dlg.Asked);
        Assert.Contains("2/3", Assert.Single(dlg.Errors));
        Assert.Null(App.Model.Status.Msg);
        Assert.Empty(Directory.GetFileSystemEntries(info.DstDir));
        Assert.All(wavs, w => Assert.True(File.Exists(w)));
      }
      finally
      {
        App.Model.Status.Msg = null;
        App.Model.Status.State = enAppState.IDLE;
      }
    }

    [Fact]
    public void noWarningForNormalRecordings()
    {
      TestDialog dlg = new TestDialog();
      UserQuestion.Dialog = dlg;
      createWav("20250510_225950.wav");
      GuanoHelper.append(createWav("20250510_230050.wav"), "GUANO|Version:1.0\nTE:1\n");
      Assert.True(Project.createPrjFromWavs(createInfo(), App.Model.DefaultModelParams[0]));
      Assert.Empty(dlg.Asked);
      Assert.Empty(dlg.Errors);
    }

    // there are no sound files at all or none within the selected time span
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void sourceIsKeptIfNoPrjIsCreated(bool hasWav)
    {
      string file = hasWav ? createWav("20250510_225950.wav") : Path.Combine(_dir, "notes.txt");
      if (!hasWav)
        File.WriteAllText(file, "text");
      PrjInfo info = createInfo();
      info.StartTime = new DateTime(2099, 1, 1);
      info.RemoveSource = true;
      Assert.False(Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]));
      Assert.True(File.Exists(file));
    }

    [Theory]
    [InlineData("notime.wav", "yes", 0)]
    [InlineData("notime.wav", "no", 2)]
    [InlineData("", "yes", 2)]            // no sound file
    public void scriptIsInformedIfNoPrjIsCreated(string wavName, string answer, int expected)
    {
      if (wavName != "")
        createWav(wavName);
      string dstDir = _app.createTempDir();
      string script = createScript($"=(setAnswer(\"USE_FILE_DATE\", \"{answer}\"))",
        $"=(createPrjFromFiles(\"Test\", \"{_dir.Replace('\\', '/')}\", \"{dstDir.Replace('\\', '/')}\", 30, 5.0, 49.1, 8.1, TRUE, TRUE))");
      Assert.Equal(expected, CmdLine.main(new string[] { "--script", script }));
      Assert.Equal(expected == 0, Directory.Exists(Path.Combine(dstDir, "Test")));
    }

    [Fact]
    public void scriptIsInformedAboutTimeExpansion()
    {
      GuanoHelper.append(createWav("20250510_225950.wav"), "GUANO|Version:1.0\nTE:10\n");
      string dstDir = _app.createTempDir();
      string script = createScript(
        $"=(createPrjFromFiles(\"Test\", \"{_dir.Replace('\\', '/')}\", \"{dstDir.Replace('\\', '/')}\", 30, 5.0, 49.1, 8.1, TRUE, TRUE))");
      Assert.Equal(2, CmdLine.main(new string[] { "--script", script }));
      Assert.False(Directory.Exists(Path.Combine(dstDir, "Test")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void existingInfoFiles(bool replace)
    {
      TestDialog dlg = new TestDialog { Answer = replace };
      UserQuestion.Dialog = dlg;
      foreach (string name in new string[] { "20250510_225950.wav", "20250510_230050.wav" })
        ElekonInfoFile.create(createWav(name), 10, 20, new DateTime(2025, 5, 10), "SN01");
      PrjInfo info = createInfo();
      Assert.True(Project.createPrjFromWavs(info, App.Model.DefaultModelParams[0]));

      // only one question for all files
      Assert.Equal(new enQuestion[] { enQuestion.REPLACE_INFO_FILES }, dlg.Asked);
      string wavDir = Path.Combine(info.DstDir, "Test", AppParams.DIR_WAVS);
      foreach (string name in new string[] { "20250510_225950.xml", "20250510_230050.xml" })
        Assert.Equal(replace, ElekonInfoFile.read(Path.Combine(wavDir, name)).GPS.Position.StartsWith("49.123"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void newerBatInfo(bool overwrite)
    {
      string dstDir = _app.createTempDir();
      string src = Path.Combine(_dir, "batinfo.json");
      string dst = Path.Combine(dstDir, "batinfo.json");
      File.WriteAllText(src, "new");
      File.WriteAllText(dst, "old");
      File.SetLastWriteTime(dst, DateTime.Now.AddDays(-1));
      UserQuestion.setCmdLineAnswer(enQuestion.UPDATE_BAT_INFO, overwrite);
      BatInfo.copyInfoFileAfterSetup(_dir, dstDir);
      Assert.Equal(overwrite ? "new" : "old", File.ReadAllText(dst));
    }
  }
}
