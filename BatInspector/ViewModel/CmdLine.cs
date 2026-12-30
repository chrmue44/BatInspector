using NAudio.SoundFont;
using libParser;
using System;
using System.IO;
using System.Reflection;

namespace BatInspector
{
  public class CmdLine
  {
    public static int main(string[] args)
    {
      int retVal = 0;
      if(args.Length == 0)
        return 1;

      if (!readAnswers(args, out string errText))
      {
        Console.WriteLine(errText);
        return 1;
      }

      switch(args[0]) 
      {
        case "--script":
          if(args.Length > 1)
            retVal = runScript(args[1]);
          else
          {
            Console.WriteLine("usage: --script <script file> [--answer <question>=<yes|no>] ...");
            Console.WriteLine("questions: " + UserQuestion.getHelp());
            retVal = 1;
          }
          break;

        case "--version":
          Version? version = Assembly.GetExecutingAssembly().GetName().Version;
          DateTime linkTimeLocal = System.IO.File.GetLastWriteTime(Assembly.GetExecutingAssembly().Location);
          string versionStr = "BatInspector V???";
          if(version != null)
            versionStr = "BatInspector V" + version.ToString() + " " + linkTimeLocal.ToString();
          Console.WriteLine(versionStr);
          break;
        case "--crypt":
          if (args.Length > 1)
            retVal = ExportPlatforms.genKeyFile(args[1]);
          else
          {
            Console.WriteLine("usage: --crypt <file with API keys>");
            retVal = 1;
          }
          break;
        default:
          Console.WriteLine("unkonwn option: " + args[0]);
          break;
      }
      return retVal;
    }


    /// <summary>
    /// read all options '--answer question=yes|no'
    /// </summary>
    /// <returns>false if an option is invalid</returns>
    public static bool readAnswers(string[] args, out string errText)
    {
      errText = "";
      for (int i = 0; i < args.Length; i++)
      {
        if (args[i] != "--answer")
          continue;
        i++;
        string[] parts = (i < args.Length) ? args[i].Split('=') : new string[0];
        if (parts.Length != 2)
        {
          errText = "usage: --answer <question>=<yes|no>, questions: " + UserQuestion.getHelp();
          return false;
        }
        if (!UserQuestion.parse(parts[0], parts[1], out enQuestion id, out bool answer, out errText))
          return false;
        UserQuestion.setCmdLineAnswer(id, answer);
      }
      return true;
    }


    /// <summary>
    /// execute a script and wait until it is finished
    /// </summary>
    /// <param name="script">full path or name of a script in one of the script directories</param>
    /// <returns>0: ok, 1: script could not be started, 2: ERROR_LEVEL is set, 3: script returned a value != 0</returns>
    public static int runScript(string script) 
    {
      string fullPath = Path.Combine(AppParams.AppDataPath, AppParams.DIR_SCRIPT, script);
      if (!File.Exists(fullPath))
        fullPath = Path.Combine(AppParams.Inst.ScriptInventoryPath, script);
      if (!File.Exists(fullPath))
      {
        DebugLog.log($"script not found: {script}", enLogType.ERROR);
        return 1;
      }

      int retVal = 1;
      // The process ends when this method returns, therefore wait for the script. It runs in its own
      // thread, because commands waiting for async methods would block forever in the GUI thread.
      Thread thread = new Thread(() =>
      {
        try
        {
          retVal = App.Model.Scripter.runScript(fullPath, false, true);
        }
        catch (Exception ex)
        {
          DebugLog.log($"error executing script {fullPath}: {ex}", enLogType.ERROR);
        }
      });
      thread.Start();
      thread.Join();
      return retVal;
    }
  }
}
