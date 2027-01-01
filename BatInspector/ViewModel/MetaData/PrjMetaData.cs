using libParser;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace BatInspector
{
  
  public enum enMetaData
  {
    XML = 0,
    GUANO = 1,
    AUTO = 2, // check individually for each file (slower)
  }

  public class PrjMetaData
  {
    public PrjMetaData() { }
    public BatRecord MetaData { get { return getMetaData(); } }

    public static void parsePosition(string gpsPos, out double lat, out double lon)
    {
      string[] pos = gpsPos.Split(' ');
      lat = 0.0;
      lon = 0.0;
      if (pos.Length == 2)
      {
        double.TryParse(pos[0], NumberStyles.Any, CultureInfo.InvariantCulture, out lat);
        double.TryParse(pos[1], NumberStyles.Any, CultureInfo.InvariantCulture, out lon);
      }
    }

    public static BatRecord retrieveMetaData(string wavName, Guano? guano, enMetaData metaData)
    {
      BatRecord retVal = new BatRecord();

      if (metaData == enMetaData.AUTO)
      {
        if (guano != null)
          metaData = enMetaData.GUANO;
        else
          metaData = enMetaData.XML;
      }
      switch (metaData)
      {
        case enMetaData.XML:
          string infoFileName = wavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
          retVal = ElekonInfoFile.read(infoFileName);
          break;

        case enMetaData.GUANO:
          retVal = (guano != null) ? guano.getMetaData() : new BatRecord();
          addMissingValues(retVal, wavName);
          break;
      }
      return retVal;
    }

    /// <summary>
    /// fill values which are missing in the Guano data with the values from the XML info file (if present)
    /// </summary>
    /// <param name="rec">data read from Guano</param>
    /// <param name="wavName">full name of the wav file</param>
    private static void addMissingValues(BatRecord rec, string wavName)
    {
      string infoFileName = wavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
      if (!File.Exists(infoFileName))
        return;
      BatRecord xml = ElekonInfoFile.read(infoFileName);
      rec.FileName = firstValid(rec.FileName, xml.FileName);
      rec.DateTime = firstValid(rec.DateTime, xml.DateTime);
      rec.SN = firstValid(rec.SN, xml.SN);
      rec.Firmware = firstValid(rec.Firmware, xml.Firmware);
      rec.Samplerate = firstValid(rec.Samplerate, xml.Samplerate);
      rec.Gain = firstValid(rec.Gain, xml.Gain);
      rec.InputFilter = firstValid(rec.InputFilter, xml.InputFilter);
      rec.Duration = firstValid(rec.Duration, xml.Duration);
      rec.PeakValue = firstValid(rec.PeakValue, xml.PeakValue);
      rec.Temparature = firstValid(rec.Temparature, xml.Temparature);
      rec.Humidity = firstValid(rec.Humidity, xml.Humidity);
      rec.Trigger.TriggerType = firstValid(rec.Trigger.TriggerType, xml.Trigger.TriggerType);
      rec.Trigger.Level = firstValid(rec.Trigger.Level, xml.Trigger.Level);
      rec.Trigger.EventLength = firstValid(rec.Trigger.EventLength, xml.Trigger.EventLength);
      rec.Trigger.Filter = firstValid(rec.Trigger.Filter, xml.Trigger.Filter);
      rec.Trigger.Frequency = firstValid(rec.Trigger.Frequency, xml.Trigger.Frequency);

      // recorders without GPS fix write the position 0.0 0.0
      parsePosition(rec, out double lat, out double lon);
      if ((lat == 0.0) && (lon == 0.0))
        rec.GPS.Position = xml.GPS.Position;
    }

    private static string firstValid(string? val1, string? val2)
    {
      return !string.IsNullOrEmpty(val1) ? val1 : (val2 ?? "");
    }

    /// <summary>
    /// copy the positions from the XML info files to the Guano data of the wav files
    /// </summary>
    /// <param name="wavDir">full path of directory containing wavs and xmls</param>
    public static void copyLocationsToGuano(string wavDir)
    {
      foreach (string wavName in Directory.GetFiles(wavDir, "*" + AppParams.EXT_WAV))
      {
        string position = retrieveMetaData(wavName, enMetaData.XML).GPS.Position;
        if (!string.IsNullOrEmpty(position))
          Guano.replacePosition(wavName, position);
      }
    }

    /// <summary>
    /// replace the positions of an existing project depending on the settings in the info struct
    /// </summary>
    /// <param name="wavDir">full path of the directory containing the recordings</param>
    /// <param name="metaData">location of the meta data of the project</param>
    public static void overwriteLocations(PrjInfo info, string wavDir, enMetaData metaData)
    {
      // info files are needed to assign the positions, if there are none create them temporarily
      List<string> tempFiles = new List<string>();
      if (metaData == enMetaData.GUANO)
      {
        foreach (string wavName in Directory.GetFiles(wavDir, "*" + AppParams.EXT_WAV))
        {
          string xmlName = Path.ChangeExtension(wavName, AppParams.EXT_INFO);
          if (!File.Exists(xmlName))
          {
            ElekonInfoFile.write(xmlName, retrieveMetaData(wavName, enMetaData.GUANO));
            tempFiles.Add(xmlName);
          }
        }
      }
      replaceLocations(info, wavDir, Stopwatch.StartNew());
      if (metaData == enMetaData.GUANO)
        copyLocationsToGuano(wavDir);
      foreach (string f in tempFiles)
        File.Delete(f);
    }

    public static BatRecord retrieveMetaData(Project prj, string wavName)
    {
      string fullWavName = Path.Combine(prj.PrjDir, prj.WavSubDir, wavName);
      return retrieveMetaData(fullWavName, prj.MetaData);
    }

    public static BatRecord retrieveMetaData(string fullWavPath, enMetaData metaData)
    {
      BatRecord r = new BatRecord();

      string infoFileName = fullWavPath.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
      if(metaData == enMetaData.AUTO)
      {
        if (File.Exists(infoFileName))
          metaData = enMetaData.XML;
        else
          metaData = enMetaData.GUANO;
      }

      switch (metaData)
      {
        case enMetaData.AUTO:
          break;

        case enMetaData.XML:
          r = ElekonInfoFile.read(infoFileName);
          break;

        case enMetaData.GUANO:
          {
            WavFile w = new WavFile();
            w.readFile(fullWavPath);
            if (w.Guano != null)
              r = w.Guano.getMetaData();
            addMissingValues(r, fullWavPath);
          }
          break;
      }
      return r;
    }

    public static BatRecord retrieveMetaData(string path, string wavName, enMetaData metaData)
    {
      string fullWavName = Path.Combine(path, wavName);
      return retrieveMetaData(fullWavName, metaData);
    }

    public static void setMetaData(Project prj, string wavName, BatRecord rec)
    {
      string fullWavName = Path.Combine(prj.PrjDir, prj.WavSubDir, wavName);
      string infoFileName = fullWavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
      enMetaData metaData = enMetaData.AUTO;
      if (prj.MetaData == enMetaData.AUTO)
      {
        if (File.Exists(infoFileName))
          metaData = enMetaData.XML;
        else
          metaData = enMetaData.GUANO;
      }
      else
        metaData = prj.MetaData;

      switch (metaData)
      {
        case enMetaData.GUANO:
          WavFile wav = new WavFile();
          wav.readFile(fullWavName);
          wav.addGuanoMetaData(rec, 1);
          wav.saveFile();
          break;

        case enMetaData.XML:
          ElekonInfoFile.write(infoFileName, rec);
          break;
      }
    }

    public static void parsePosition(BatRecord rec, out double lat, out double lon)
    {
      parsePosition(rec.GPS.Position, out lat, out lon);
    }

    public static string formatPosition(string position, int decimals)
    {
      parsePosition(position, out double lat, out double lon);
      string fmt = "N" + decimals.ToString();
      string retVal = lat.ToString(fmt, CultureInfo.InvariantCulture) + " " +
                      lon.ToString(fmt, CultureInfo.InvariantCulture);
      return retVal;
    }

    public static bool checkDateTimeInFileName(string fileName)
    {
      DateTime? res = getDateTimeFromFileNameInternal(fileName);
      return (res != null);
    }

    public static DateTime getDateTimeFromFileName(string fileName)
    {
      DateTime? res = getDateTimeFromFileNameInternal(fileName);
      if (res != null)
        return (DateTime)res;
      else
        return System.IO.File.GetLastWriteTime(fileName);
    }

    public static void getPositionFromMetaData(string wavName, out double lat, out double lon)
    {
      string fName = wavName.ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
      BatRecord info = ElekonInfoFile.read(fName);
      PrjMetaData.parsePosition(info, out lat, out lon);
    }

    /// <summary>
    /// create the info files for the parts of a split wav file
    /// </summary>
    /// <param name="fName">full name of the original wav file</param>
    /// <param name="newNames">full names of the parts (must exist)</param>
    /// <param name="maxLen">length of a part [s]</param>
    public static void createSplitXmls(string fName, string[] newNames, double maxLen)
    {
      BatRecord rec = PrjMetaData.retrieveMetaData(fName, enMetaData.XML);
      DateTime start = AnyType.getDate(rec.DateTime);
      for (int i = 0; i < newNames.Length; i++)
      {
        rec.FileName = Path.GetFileName(newNames[i]);
        if (start != DateTime.MinValue)
          rec.DateTime = start.AddSeconds(i * maxLen).ToString(ElekonInfoFile.DATE_FORMAT, CultureInfo.InvariantCulture);
        WavFile wav = new WavFile();
        if (wav.readFile(newNames[i]) == 0)
        {
          double duration = (double)wav.AudioSamples.Length / wav.FormatChunk.Frequency;
          rec.Duration = duration.ToString(CultureInfo.InvariantCulture) + " Sec";
        }
        string xmlName = newNames[i].ToLower().Replace(AppParams.EXT_WAV, AppParams.EXT_INFO);
        ElekonInfoFile.write(xmlName, rec);
      }
    }

    private static DateTime? getDateTimeFromFileNameInternal(string fileName)
    {
      DateTime? retVal = null;

      string baseName = Path.GetFileNameWithoutExtension(fileName);
      char[] splitter = new char[] { '_', '-' };
      string[] token = baseName.Split(splitter);
      if (token.Length > 1)
      {
        string dateStr = "";
        string timeStr = "";
        foreach (string t in token)
        {
          string str = Utils.removeNonNumerics(t);
          if (str.Length == 8)
          {
            try
            {
              DateTime tim = DateTime.ParseExact(str, "yyyyMMdd", CultureInfo.InvariantCulture);
              dateStr = str;
            }
            catch { }
          }
          if (str.Length == 6)
          {
            try
            {
              DateTime tim = DateTime.ParseExact(str, "HHmmss", CultureInfo.InvariantCulture);
              timeStr = str;
            }
            catch { }
          }
        }
        if ((dateStr.Length > 1) && (timeStr.Length > 1))
        {
          dateStr += " " + timeStr;
          retVal = DateTime.ParseExact(dateStr, "yyyyMMdd HHmmss", CultureInfo.InvariantCulture);
        }
      }
      return retVal;
    }


    private static bool readGpxFile(PrjInfo info, out Gpx? gpxFile)
    {
      bool retVal = true;
      gpxFile = null;
      // read gpx file if needed
      if (info.OverwriteLocation)
      {
        if (info.LocSourceGpx)
        {
          gpxFile = Gpx.read(info.GpxFile);
          if (gpxFile == null)
          {
            DebugLog.log("gpx file not readable: " + info.GpxFile, enLogType.ERROR);
            retVal = false;
          }
        }
      }
      return retVal;
    }

    private static bool readKmlFile(PrjInfo info, out Kml kmlFile)
    {
      bool retVal = true;
      Kml? kml = null;
      // read gpx file if needed
      if (info.OverwriteLocation)
      {
        if (info.LocSourceKml)
        {
          kml = Kml.read(info.GpxFile);
          if (kml == null)
          {
            DebugLog.log("kml file not readable: " + info.GpxFile, enLogType.ERROR);
            retVal = false;
          }
        }
      }
      kmlFile = kml ?? new Kml(); 
      return retVal;
    }

    private static bool readLoctxtFile(PrjInfo info, LocFileSettings pars, out LocFileTxt? txtFile)
    {
      bool retVal = true;
      txtFile = null;
      // read gpx file if needed
      if (info.OverwriteLocation)
      {
        if (info.LocSourceTxt)
        {
          txtFile = LocFileTxt.read(info.GpxFile, pars);
          if (txtFile == null)
          {
            DebugLog.log("txt location file not readable: " + info.GpxFile, enLogType.ERROR);
            retVal = false;
          }
        }
      }
      return retVal;
    }

    /// <summary>
    /// get the time of a recording in order to compare it with the UTC times of a gpx file
    /// </summary>
    /// <param name="xmlName">full name of the info file, the wav file is expected in the same directory</param>
    /// <param name="zoneKnown">false: no time zone available, the local time of this computer is assumed</param>
    /// <returns>UTC if zoneKnown = true, otherwise local time (Kind = Local)</returns>
    private static DateTime getRecordingTime(string xmlName, out bool zoneKnown)
    {
      string wavName = Path.ChangeExtension(xmlName, AppParams.EXT_WAV);
      bool wavExists = File.Exists(wavName);
      DateTime? utc = wavExists ? Guano.readUtcTime(wavName) : null;
      zoneKnown = utc != null;
      return utc ?? DateTime.SpecifyKind(getDateTimeFromFileName(wavExists ? wavName : xmlName), DateTimeKind.Local);
    }

    /// <summary>
    /// replace locations in xml files with locations from a gpx file. Assignments of location to the XML file is via time stamp
    /// </summary>
    /// <param name="xmlfiles">list if xml files</param>
    /// <param name="wavDir">directory containing the xml files</param>
    /// <param name="gpxFile">name of the gpx file with location information</param>
    private static void replaceLocationsInXmls(string[] xmlfiles, string wavDir, Gpx? gpxFile)
    {
      DebugLog.log("replace locations from gpx file...", enLogType.INFO);
      if (gpxFile != null)
      {
        int found = 0;             // recordings within the track
        int foundIfUtc = 0;        // same if the clock of the recorder was set to UTC instead of local time
        foreach (string fName in xmlfiles)
        {
          BatRecord f = ElekonInfoFile.read(fName);
          DateTime t = getRecordingTime(fName, out bool zoneKnown);
          double[] pos = gpxFile.getPosition(t);
          bool ok = (pos[0] != 0.0) || (pos[1] != 0.0);
          if (ok)
            found++;
          double[] posIfUtc = zoneKnown ? pos : gpxFile.getPosition(DateTime.SpecifyKind(t, DateTimeKind.Utc));
          if ((posIfUtc[0] != 0.0) || (posIfUtc[1] != 0.0))
            foundIfUtc++;

          if (!ok)
            DebugLog.log($"no position found for {fName}, time: {t.ToUniversalTime():yyyy-MM-dd HH:mm:ss} UTC", enLogType.ERROR);
          else
            f.GPS.Position = pos[0].ToString(CultureInfo.InvariantCulture) + " " + pos[1].ToString(CultureInfo.InvariantCulture);
          string dstName = Path.GetFileName(fName);
          dstName = Path.Combine(wavDir, dstName);
          ElekonInfoFile.write(dstName, f);
        }
        DebugLog.log($"{found} of {xmlfiles.Length} recordings are within the gpx track", enLogType.INFO);
        if (foundIfUtc > found)
          DebugLog.log($"only {found} of {xmlfiles.Length} recordings are within the gpx track, but {foundIfUtc} if the times in the file names were UTC. " +
                       "Please check the clock of the recorder", enLogType.WARNING);
      }
      else
        DebugLog.log("replaceLocationsInXmls: gpxFile = null", enLogType.ERROR);
    }

    /// <summary>
    /// replace locations in xml files with locations from a text file. Assignments of location to the XML file is via time stamp
    /// </summary>
    /// <param name="xmlfiles">list if xml files</param>
    /// <param name="wavDir">directory containing the xml files</param>
    /// <param name="kmlFile">name of the kml file with location information</param>
    private static void replaceLocationsInXmls(string[] xmlfiles, string wavDir, Kml kmlFile)
    {
      DebugLog.log("replace locations from kml file...", enLogType.INFO);
      kmlFile.readPositions();
      foreach (string fName in xmlfiles)
      {
        BatRecord f = ElekonInfoFile.read(fName);
        double[] posOld = { 90, 0 };
        double[] pos = kmlFile.getPosition(fName);
        if (pos[0] < 1e-6)
          pos = posOld;
        else
          posOld = pos;
        f.GPS.Position = pos[0].ToString(CultureInfo.InvariantCulture) + " " + pos[1].ToString(CultureInfo.InvariantCulture);
        string dstName = Path.GetFileName(fName);
        dstName = Path.Combine(wavDir, dstName);
        ElekonInfoFile.write(dstName, f);
      }
    }

    /// <summary>
    /// replace locations in xml files with locations from a text file. Assignments of location to the XML file is via time stamp
    /// </summary>
    /// <param name="xmlfiles">list if xml files</param>
    /// <param name="wavDir">directory containing the xml files</param>
    /// <param name="txtFile">name of the text file with location information</param>
    private static void replaceLocationsInXmls(string[] xmlfiles, string wavDir, LocFileTxt txtFile)
    {
      DebugLog.log("replace locations from txt file...", enLogType.INFO);
      foreach (string fName in xmlfiles)
      {
        BatRecord f = ElekonInfoFile.read(fName);
        double[] posOld = { 90, 0 };
        DateTime t = AnyType.getDate(f.DateTime);
        double[] pos = txtFile.getPosition(fName, t);
        if (pos[0] < 1e-6)
          pos = posOld;
        else
          posOld = pos;
        f.GPS.Position = pos[0].ToString(CultureInfo.InvariantCulture) + " " + pos[1].ToString(CultureInfo.InvariantCulture);
        string dstName = Path.GetFileName(fName);
        dstName = Path.Combine(wavDir, dstName);
        ElekonInfoFile.write(dstName, f);
      }
    }

    /// <summary>
    /// replace location in XML files with a fixed location
    /// </summary>
    /// <param name="xmlfiles">list of xml files</param>
    /// <param name="wavDir">directory containing the xml files</param>
    /// <param name="lat">new latitude</param>
    /// <param name="lon">new longitude</param>
    private static void replaceLocationsInXmls(string[] xmlfiles, string wavDir, double lat, double lon)
    {
      DebugLog.log("replace locations with fix location...", enLogType.INFO);
      foreach (string fName in xmlfiles)
      {
        BatRecord f = ElekonInfoFile.read(fName);
        f.GPS.Position = lat.ToString(CultureInfo.InvariantCulture) + " " + lon.ToString(CultureInfo.InvariantCulture);
        string dstName = Path.GetFileName(fName);
        dstName = Path.Combine(wavDir, dstName);
        ElekonInfoFile.write(dstName, f);
      }
    }


    /// <summary>
    /// replace locations in all files in a given directory depending on the settings in the info struct
    /// </summary>
    /// <param name="info"></param>
    /// <param name="wavDir">full path of directory containing wavs and/or xmls</param>
    /// <param name="t"></param>
    public static void replaceLocations(PrjInfo info, string wavDir, Stopwatch t)
    {
      // replace gpx locations
      string[] xmlFiles = Directory.GetFiles(wavDir, "*.xml");
      if (info.OverwriteLocation && info.LocSourceGpx)
      {
        DebugLog.log($"replace locations from gpx file... at {t.Elapsed}", enLogType.INFO);
        bool ok = readGpxFile(info, out Gpx? gpxFile);
        if (ok)
          replaceLocationsInXmls(xmlFiles, wavDir, gpxFile);
        else
          DebugLog.log("error reading GPX file, could not generate location information", enLogType.ERROR);
      }
      else if (info.OverwriteLocation && info.LocSourceKml)
      {
        DebugLog.log($"replace locations from kml file... at {t.Elapsed}", enLogType.INFO);
        bool ok = readKmlFile(info, out Kml kmlFile);
        if (ok)
          replaceLocationsInXmls(xmlFiles, wavDir, kmlFile);
        else
          DebugLog.log("error reading KML file, could not generate location information", enLogType.ERROR);
      }
      else if (info.OverwriteLocation && info.LocSourceTxt)
      {
        DebugLog.log($"replace locations from txt file... at {t.Elapsed}", enLogType.INFO);
        bool ok = readLoctxtFile(info, AppParams.Inst.LocFileSettings, out LocFileTxt? txtFile);
        if (ok && (txtFile != null))
          replaceLocationsInXmls(xmlFiles, wavDir, txtFile);
        else
          DebugLog.log("error reading TXT file, could not generate location information", enLogType.ERROR);
      }
      else if (info.OverwriteLocation)
      {
        DebugLog.log($"replace locations with fixed location... at {t.Elapsed}", enLogType.INFO);
        replaceLocationsInXmls(xmlFiles, wavDir, info.Latitude, info.Longitude);
      }
    }

    public static string getDateString(DateTime date)
    {
      return AnyType.getTimeString(date).Replace("0d", "");
    }


    public static DateTime parseDate(string datStr)
    {
      DateTime retVal = new DateTime();
      string[] str = datStr.Split(' ');
      if (str.Length == 1)
        str = datStr.Split('T');

      if (str.Length == 2)
      {
        string[] date = str[0].Split('.');
        if (date.Length == 3)
        {
          string[] tim = str[1].Split(':');
          if (tim.Length == 3)
          {
            bool ok = int.TryParse(date[0], out int dd);
            ok &= int.TryParse(date[1], out int mm);
            ok &= int.TryParse(date[2], out int yyyy);
            ok &= int.TryParse(tim[0], out int hh);
            ok &= int.TryParse(tim[1], out int min);
            if (ok)
              retVal = new DateTime(yyyy, mm, dd, hh, min, 0);
          }
        }
      }
      // e.g. 2025-05-10T22:59:50 (format in the XML info files)
      if (retVal == DateTime.MinValue)
        retVal = AnyType.getDate(datStr);
      return retVal;
    }


    //TODO: very ugly: find a better way to do this
    public static void initUninitializedValues(ref BatRecord rec)
    {
      if (rec.DateTime == null)
        rec.DateTime = "";
      if (rec.Duration == null)
        rec.Duration = "";
      if (rec.FileName == null)
        rec.FileName = "";
      if (rec.Gain == null)
        rec.Gain = "";
      if (rec.GPS == null)
        rec.GPS = new BatRecordGPS();
      if (rec.GPS.Position == null)
        rec.GPS.Position = "";
      if (rec.InputFilter == null)
        rec.InputFilter = "";
      if (rec.PeakValue == null)
        rec.PeakValue = "";
      if (rec.Samplerate == null)
        rec.Samplerate = "";
      if (rec.Trigger == null)
        rec.Trigger = new BatRecordTrigger();
      if (rec.Trigger.Filter == null)
        rec.Trigger.Filter = "";
      if (rec.Trigger.Frequency == null)
        rec.Trigger.Frequency = "";
      if (rec.Trigger.Level == null)
        rec.Trigger.Level = "";
      if (rec.Temparature == null)
        rec.Temparature = "";
      if (rec.Humidity == null)
        rec.Humidity = "";
    }



    private BatRecord getMetaData()
    {
      BatRecord record = new BatRecord();
      return record;
    }
  }
}
