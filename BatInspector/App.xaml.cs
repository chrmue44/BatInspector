using BatInspector.Forms;
using libParser;
using System.IO;
using System.Windows;
using System.Runtime.InteropServices;

namespace BatInspector
{
  /// <summary>
  /// Interaction logic for App.xaml
  /// </summary>
  public partial class App : System.Windows.Application
  {
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public static string[] _args;
    public static MainWindow MainWin;
    public static ViewModel Model;
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

    /*   [STAThread]
       public static void Main()
       {
         try
         {
           var application = new App();
           application.InitializeComponent();
             application.Run();
         }
         catch (Exception e)
         {
           DebugLog.log(e.ToString(),enLogType.ERROR);
           DebugLog.save();
         }
       } */

    private const int ATTACH_PARENT_PROCESS = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    protected override void OnStartup(StartupEventArgs e)
    {
      try
      {
        _args = e.Args;
        string appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                           AppParams.PROG_DAT_DIR, "log");
        DebugLog.setLogDelegate(null, null, null, appDataPath);

        // has to be known before AppParams.load(), questions may already be asked there
        if (_args.Length == 0)
          UserQuestion.Dialog = new UserDialog();
        else
          CmdLine.readAnswers(_args, out _);  // errors are reported in CmdLine.main()

        AppParams.load();
        Model = new ViewModel();
        if (_args.Length == 0)
        {
#if !DEBUG
        Installer.showSplash();
#endif
          /*
          this.Resources["colorBackGround"] = new SolidColorBrush(Color.FromArgb(0xFF, 40, 38, 43));
          this.Resources["colorForeGroundSlider"] = new SolidColorBrush(Color.FromArgb(0xFF, 70, 108, 103));
          this.Resources["colorBackGroundTextB"] = new SolidColorBrush(Color.FromArgb(0xFF, 20, 20, 20));
          this.Resources["colorBackGroundButton"] = new SolidColorBrush(Color.FromArgb(0xFF, 0xC0, 0xC0, 0xC0));
          this.Resources["colorForeGroundButton"] = new SolidColorBrush(Color.FromArgb(0xFF, 0, 0, 0));
          this.Resources["colorBackGroundToolB"] = new SolidColorBrush(Color.FromArgb(0xFF, 0xB0, 0xB0, 0xB0));
          this.Resources["colorBackGroundWindow"] = new SolidColorBrush(Color.FromArgb(0xFF, 10, 10, 10));
          this.Resources["colorBackGroundCheckB"] = new SolidColorBrush(Color.FromArgb(0xFF, 10, 10, 10));
          this.Resources["colorBackGroundCombo"] = new SolidColorBrush(Color.FromArgb(0xFF, 10, 10, 10));
          this.Resources["colorForeGroundLabel"] = new SolidColorBrush(Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0));
          this.Resources["colorBackGroundGrpFrame"] = new SolidColorBrush(Color.FromArgb(0xFF, 10, 10, 10));
          */


          DebugLog.setLogDelegate(null, null, null, AppParams.LogDataPath);
          MainWin = new MainWindow();
          this.MainWindow = MainWin;
          MainWin.Show();
          // bool ok = Installer.checkTools("3.10", "1.0.6");
          // if (ok)
          //        this.StartupUri = new System.Uri("Forms/MainWindow.xaml", System.UriKind.Relative);
          // else
          //   this.StartupUri = new System.Uri("Forms/frmInstall.xaml", System.UriKind.Relative);
        }
        else
        {
          if (!AttachConsole(ATTACH_PARENT_PROCESS))
            AllocConsole();
          DebugLog.setLogDelegate(logConsole, null, null, AppParams.LogDataPath);
          int ret = CmdLine.main(_args);
          DebugLog.save();
          System.Environment.Exit(ret);
        }
      }
      catch (Exception ex)
      {
        DebugLog.log(ex.ToString(), enLogType.ERROR);
        DebugLog.save();
        // command line mode: there is no window, the process would never end
        if (e.Args.Length > 0)
          System.Environment.Exit(1);
      }
    }

    void logConsole(stLogEntry entry)
    {
      string str = entry.Time.ToString() + "  " + entry.Type.ToString() + ": " + entry.Text;
      Console.WriteLine(str);
    }
  }
}