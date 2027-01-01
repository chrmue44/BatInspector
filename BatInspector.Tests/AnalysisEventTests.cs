using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// event Analysis.FileChanged, it is used by the GUI to update the controls
  /// </summary>
  public class AnalysisEventTests : IClassFixture<AppFixture>, IDisposable
  {
    readonly List<string> _changed = new List<string>();

    readonly string _report;

    public AnalysisEventTests(AppFixture app)
    {
      // work with a copy, because read() may add missing columns to the file
      _report = Path.Combine(app.createTempDir(), "report.csv");
      File.Copy(TestFiles.get("20220906", "report_BatDetect2_GermanBats.pth.tar.csv"), _report);
      Analysis.FileChanged += onChange;
    }

    public void Dispose()
    {
      Analysis.FileChanged -= onChange;
    }

    void onChange(string wavName)
    {
      _changed.Add(wavName);
    }

    Analysis read(bool updateCtls)
    {
      Analysis analysis = new Analysis(updateCtls, enModel.BAT_DETECT2);
      analysis.read(_report, App.Model.DefaultModelParams, enMetaData.XML);
      Assert.NotEmpty(analysis.Files);
      Assert.NotEmpty(analysis.Files[0].Calls);
      return analysis;
    }

    [Fact]
    public void readingDoesNotRaiseEvent()
    {
      read(true);
      Assert.Empty(_changed);
    }

    [Fact]
    public void everyChangeRaisesEvent()
    {
      Analysis analysis = read(true);
      string name = analysis.Files[0].Name;
      AnalysisCall call = analysis.Files[0].Calls[0];

      call.setString(Cols.SPECIES_MAN, "PPIP");
      Assert.Equal(new string[] { name }, _changed);
      call.setDouble(Cols.F_MIN, 45000);
      call.setInt(Cols.NR, 1);
      analysis.updateControls("other.wav");
      Assert.Equal(new string[] { name, name, name, "other.wav" }, _changed);
    }

    // the subscriber reads the data again, therefore they have to be changed before
    [Fact]
    public void newValueIsAvailableInEvent()
    {
      AnalysisCall call = read(true).Files[0].Calls[0];
      string value = "";
      Action<string> handler = name => value = call.getString(Cols.SPECIES_MAN);
      Analysis.FileChanged += handler;
      try
      {
        call.setString(Cols.SPECIES_MAN, "PPIP");
      }
      finally
      {
        Analysis.FileChanged -= handler;
      }
      Assert.Equal("PPIP", value);
    }

    [Fact]
    public void noEventIfBlocked()
    {
      AnalysisCall call = read(true).Files[0].Calls[0];
      call.setString(Cols.SPECIES_MAN, "PPIP", true);
      Assert.Empty(_changed);
      Assert.Equal("PPIP", call.getString(Cols.SPECIES_MAN));
    }

    // analyses that are not displayed (e.g. for reports of multiple projects)
    [Fact]
    public void noEventIfNotDisplayed()
    {
      Analysis analysis = read(false);
      analysis.Files[0].Calls[0].setString(Cols.SPECIES_MAN, "PPIP");
      analysis.Files[0].Calls[0].setDouble(Cols.F_MIN, 45000);
      analysis.updateControls("other.wav");
      Assert.Empty(_changed);
    }

    class TestDialog : IUserDialog
    {
      public List<string> Errors { get; } = new List<string>();
      public bool ask(UserQuestion question) { return false; }
      public void showError(string text) { Errors.Add(text); }
    }

    [Fact]
    public void changesAreKeptIfReportIsLocked()
    {
      TestDialog dlg = new TestDialog();
      UserQuestion.Dialog = dlg;
      try
      {
        Analysis analysis = read(true);
        analysis.Files[0].Calls[0].setString(Cols.SPECIES_MAN, "PPIP");
        string summary = Path.Combine(Path.GetDirectoryName(_report)!, "summary.csv");
        using (new FileStream(_report, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
          Assert.False(analysis.save(_report, "", summary));
        Assert.True(analysis.Changed);
        Assert.Contains(_report, Assert.Single(dlg.Errors));

        Assert.True(analysis.save(_report, "", summary));
        Assert.False(analysis.Changed);
        Assert.Single(dlg.Errors);
        Assert.Equal("PPIP", read(false).Files[0].Calls[0].getString(Cols.SPECIES_MAN));
      }
      finally
      {
        UserQuestion.Dialog = null;
      }
    }

    // e.g. on command line
    [Fact]
    public void changesWithoutSubscriber()
    {
      Analysis.FileChanged -= onChange;
      AnalysisCall call = read(true).Files[0].Calls[0];
      call.setString(Cols.SPECIES_MAN, "PPIP");
      Assert.Equal("PPIP", call.getString(Cols.SPECIES_MAN));
    }
  }
}
