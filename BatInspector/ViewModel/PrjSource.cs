/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2027-01-01                                       
 *   Copyright (C) 2027: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/

using System.IO;
using BatInspector.Properties;

namespace BatInspector
{
  /// <summary>
  /// source for the positions of the recordings
  /// </summary>
  public enum enLocSource
  {
    FIXED,
    GPX,
    KML,
    TXT
  }

  /// <summary>
  /// contents of a source directory and the proposals derived from it for the creation of a project
  /// </summary>
  public class PrjSource
  {
    const string INVALID_CHARS = "\\/:*?\"<>|";   // not allowed in the name of a project (directory)

    /// <summary> project in the source directory, null if it only contains recordings </summary>
    public Project? Project { get; private set; } = null;
    public string PrjName { get; private set; } = "";
    public enLocSource LocSource { get; private set; } = enLocSource.FIXED;

    /// <summary> file containing the positions, empty if there is none </summary>
    public string LocFile { get; private set; } = "";
    public string RecorderId { get; private set; } = "";

    /// <summary> frequency response of the microphone can be compensated </summary>
    public bool CanCorrectMic { get { return Project?.CanCorrectMic == true; } }

    /// <param name="dir">name of an existing directory</param>
    public PrjSource(string dir)
    {
      if (!findLocFile(dir, "*.kml", enLocSource.KML) && !findLocFile(dir, "*.gpx", enLocSource.GPX))
        findLocFile(dir, "*.txt", enLocSource.TXT);
      string prjFile = Project.containsProject(dir, out _);
      if (prjFile != "")
      {
        PrjName = Path.GetFileNameWithoutExtension(prjFile);
        Project = Project.createFrom(dir);
        Project.SelectDefaultModel();
        return;
      }

      PrjName = createPrjName(new DirectoryInfo(dir).Name);
      string[] files = Directory.GetFiles(dir, "*" + AppParams.EXT_WAV);
      if (files.Length > 0)
        RecorderId = WavFile.retrieveRecorderId(files[0]);
    }

    private bool findLocFile(string dir, string pattern, enLocSource source)
    {
      string[] files = Directory.GetFiles(dir, pattern);
      if (files.Length == 0)
        return false;
      LocFile = files[0];
      LocSource = source;
      return true;
    }

    /// <param name="dirName">name of a directory or root directory (e.g. SD card)</param>
    public static string createPrjName(string dirName)
    {
      string retVal = dirName.Replace(',', '_').Replace(' ', '_');
      foreach (char c in INVALID_CHARS)
        retVal = retVal.Replace(c, '_');
      return isValidPrjName(dirName) ? retVal : retVal.Trim('_');
    }

    public static bool isValidPrjName(string name)
    {
      return (name.Trim() != "") && (name.IndexOfAny(INVALID_CHARS.ToCharArray()) < 0);
    }

    /// <summary>
    /// get the time range that includes all recordings of a directory
    /// </summary>
    /// <param name="start">time of the first recording, seconds are cut off</param>
    /// <param name="end">time of the last recording, rounded up to the next minute</param>
    /// <returns>false if there are no recordings</returns>
    public static bool getTimeRange(string dir, bool includeSubDirs, out DateTime start, out DateTime end)
    {
      start = DateTime.MinValue;
      end = DateTime.MaxValue;
      if (!Directory.Exists(dir))
        return false;
      PrjInfo info = new PrjInfo { SrcDir = dir, IncludeSubDirs = includeSubDirs, StartTime = DateTime.MinValue, EndTime = DateTime.MaxValue };
      string[] files = Project.findSoundFiles(info, out _);
      if (files.Length == 0)
        return false;
      DateTime[] times = files.Select(f => PrjMetaData.getDateTimeFromFileName(f)).ToArray();
      start = toMinutes(times.Min());
      end = toMinutes(times.Max());
      if (end < times.Max())
        end = end.AddMinutes(1);
      return true;
    }

    private static DateTime toMinutes(DateTime t)
    {
      return t.Date.AddHours(t.Hour).AddMinutes(t.Minute);
    }

    /// <summary>
    /// check the parameters for the creation of a project and set the fixed position
    /// </summary>
    /// <param name="info">parameters entered by the user</param>
    /// <param name="latitude">text entered as latitude, only used for a fixed position</param>
    /// <param name="longitude">text entered as longitude, only used for a fixed position</param>
    /// <param name="errText">message for the user</param>
    public static bool check(PrjInfo info, string latitude, string longitude, out string errText)
    {
      errText = findError(info, latitude, longitude);
      return errText == "";
    }

    private static string findError(PrjInfo info, string latitude, string longitude)
    {
      if (!Directory.Exists(info.SrcDir))
        return MyResources.frmCreatePrjSrcNotFound + info.SrcDir;
      if (!info.IsProjectFolder && string.IsNullOrEmpty(info.RecorderId))
        return MyResources.frmCreateRecorderInfoEmpty;
      if (string.IsNullOrEmpty(info.DstDir))
        return MyResources.frmCreateDestFolderEmpty;
      if (!isValidPrjName(info.Name))
        return MyResources.frmCreatePrjNameInvalid;
      string prjDir = Path.Combine(info.DstDir, info.Name);
      if (Project.containsProject(prjDir, out _) != "")
        return MyResources.frmCreatePrjExists + prjDir;
      if ((info.MaxFileCnt <= 0) || (info.MaxFileLenSec <= 0))
        return MyResources.frmCreatePrjInvalidLimits;

      info.Latitude = 0;
      info.Longitude = 0;
      // the positions of a project are only changed if requested
      if (info.IsProjectFolder && !info.OverwriteLocation)
        return "";
      if (info.LocSourceGpx || info.LocSourceKml || info.LocSourceTxt)
      {
        if (!File.Exists(info.GpxFile))
          return MyResources.gpxFileError;
      }
      else
      {
        if (!Project.parseLatitude(latitude, out double lat))
          return MyResources.LatitudeFormatError + latitude;
        if (!Project.parseLongitude(longitude, out double lon))
          return MyResources.LongitudeFormatError + longitude;
        info.Latitude = lat;
        info.Longitude = lon;
      }
      // a project is always imported completely
      if (info.IsProjectFolder)
        return "";
      if (info.StartTime > info.EndTime)
        return MyResources.frmCreatePrjInvalidTime;
      if (Project.findSoundFiles(info, out _).Length == 0)
        return MyResources.frmCreatePrjNoFiles;
      return "";
    }
  }
}
