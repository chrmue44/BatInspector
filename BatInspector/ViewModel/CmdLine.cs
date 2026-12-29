using NAudio.SoundFont;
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

      switch(args[0]) 
      {
        case "--script":
          if(args.Length > 1)
            retVal = runScript(args[1]);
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


    public static int runScript(string script) 
    {
      int retVal = 0;
      string fullPath = Path.Combine(AppParams.AppDataPath, AppParams.DIR_SCRIPT, script);
      App.Model.Scripter.runScript(fullPath, true, false);
      return retVal;
    }
  }
}
