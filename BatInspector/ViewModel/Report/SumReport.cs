/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2021-08-10                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/
using BatInspector.Properties;
using libParser;
using libScripter;
using System.Data;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Media.Imaging;



namespace BatInspector
{

  public delegate void dlgShowActivityDiag(ActivityData data, string bmpName, int classWidthMin);
  public enum enPeriod
  {
    DAILY = 0,
    WEEKLY = 1,
    MONTHLY = 2
  }

  public enum enPlatform
  {
    NONE,
    INATURALIST,
    MULTIBASE,
  }

  public class ReportListItem
  {
    public string ReportName { get; set; } = "";
    public string SummaryName { get; set; } = "";
    public string PrjDir { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
  }

  [DataContract]
  public class SumReportItem
  {
    [DataMember]
    public DateTime Date { get; set; }
    [DataMember]
    public int Days { get; set; }
    [DataMember]
    public double Latitude { get; set; }
    [DataMember]
    public double Longitude { get; set; }
    [DataMember]
    public string Location { get; set; } = "";
    [DataMember]
    public string CreatedBy { get; set; } = "";
    [DataMember]
    public double TempMin { get; set; }
    [DataMember]
    public double TempMax { get; set; }
    [DataMember]
    public double HumidityMin { get; set; }
    [DataMember]
    public double HumidityMax { get; set; }
    [DataMember]
    public List<SumItem> SpecList { get; set; }

    public SumReportItem()
    {
      SpecList = new List<SumItem>();
      TempMin = 100;
      TempMax = -100;
      HumidityMin = 100;
      HumidityMax = 0;
    }
  }


  [DataContract]
  public class SumReportJson
  {
    [DataMember]
    public List<string> Species { get; set; }

    [DataMember]
    public List<SumReportItem> Days { get; set; }

    public SumReportJson()
    {
      Species = new List<string>();
      Days = new List<SumReportItem>();
      Activities = new List<ActivityItem>();
    }

    [DataMember]
    public List<ActivityItem> Activities { get; set; }

    public string getPerCentStr(string spec, int decimals)
    {
      double sumTotal = 0.0;
      double sumSpec = 0.0;
      foreach (SumReportItem it in Days)
      {
        foreach (SumItem s in it.SpecList)
        {
          if ((s.Species != "?") && !SpeciesInfos.isSocial(s.Species))
          {
            sumTotal += s.Count;
            if (s.Species.ToLower() == spec.ToLower())
              sumSpec += s.Count;
          }
        }
      }
      double perCent = sumSpec / sumTotal * 100;
      string formatStr = "0.";
      for (int i = 0; i < decimals; i++)
        formatStr += "0";
      string str = perCent.ToString(formatStr, CultureInfo.InvariantCulture);
      return str;
    }

    /// <summary>
    /// calculates the fraction of the total activity for the species
    /// </summary>
    /// <param name="species">abbreviation of species</param>
    /// <returns>fraction of total activity (0..1)</returns>
    public double getActivityPercentage(string species)
    {
      double sum = 0.0;
      double act = 0.0;
      foreach (ActivityItem it in Activities)
      {
        sum += it.Activity;
        if (it.Species == species)
          act = it.Activity;
      }

      return act / sum;
    }

    public string getActivityPercentageStr(string spec, int decimals)
    {
     
      double perCent = getActivityPercentage(spec) * 100;
      string formatStr = "0.";
      for (int i = 0; i < decimals; i++)
        formatStr += "0";
      string str = perCent.ToString(formatStr, CultureInfo.InvariantCulture);
      return str;
    }


    /// <summary>
    /// species for the lists in reports: social calls (SOC_xxx) count as evidence of the
    /// species itself, '?' and the generic 'Social' are omitted
    /// </summary>
    public List<string> getEvidencedSpecies()
    {
      List<string> retVal = new List<string>();
      foreach (string spec in Species)
      {
        if ((spec == "?") || (spec.ToLower() == "social"))
          continue;
        string baseSpec = SpeciesInfos.getBaseSpecies(spec);
        if (!retVal.Exists(x => x.ToLower() == baseSpec.ToLower()))
          retVal.Add(baseSpec);
      }
      retVal.Sort();
      return retVal;
    }

    /// <summary>
    /// number of social calls (SOC_xxx) of a species
    /// </summary>
    /// <param name="spec">abbreviation of the species (without SOC_)</param>
    public int getSocialCount(string spec)
    {
      int retVal = 0;
      string soc = (SpeciesInfos.SOCIAL_PREFIX + spec).ToLower();
      foreach (SumReportItem it in Days)
      {
        foreach (SumItem s in it.SpecList)
        {
          if (s.Species.ToLower() == soc)
            retVal += s.Count;
        }
      }
      return retVal;
    }

    /// <summary>
    /// append the number of social calls of a species to a comment
    /// </summary>
    public string addSocialInfo(string spec, string? comment, string separator)
    {
      int cnt = getSocialCount(spec);
      if (cnt == 0)
        return comment ?? "";
      string soc = $"Sozialrufe: {cnt}";
      return string.IsNullOrEmpty(comment) ? soc : comment + separator + soc;
    }

    public string getSumStr(string spec)
    {
      int sumSpec = 0;
      foreach (SumReportItem it in Days)
      {
        foreach (SumItem s in it.SpecList)
        {
          if (s.Species.ToLower() == spec.ToLower())
            sumSpec += s.Count;
        }
      }
      return sumSpec.ToString();
    }

    public void save(string name)
    {
      try
      {
        StreamWriter file = new StreamWriter(name);
        MemoryStream stream = new MemoryStream();
        DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SumReportJson));
        ser.WriteObject(stream, this);
        StreamReader sr = new StreamReader(stream);
        stream.Seek(0, SeekOrigin.Begin);
        string str = sr.ReadToEnd();
        file.Write(JsonHelper.FormatJson(str));
        file.Close();
        DebugLog.log("summary report (json) saved to '" + name + "'", enLogType.INFO);
      }
      catch (Exception e)
      {
        DebugLog.log("failed to write summary report file:" + name + ": " + e.ToString(), enLogType.ERROR);
      }
    }


    public static SumReportJson? loadFrom(string name)
    {
      SumReportJson? retVal = null;
      FileStream? file = null;
      try
      {
        using (file = new FileStream(name, FileMode.Open, FileAccess.Read))
        {
          DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(SumReportJson));
          retVal = (SumReportJson?)ser.ReadObject(file);
          if (retVal == null)
            DebugLog.log($"file {name} not well formed!", enLogType.ERROR);
        }
      }
      catch(Exception ex)
      {
        DebugLog.log($"error reading file {name}: {ex.ToString()}", enLogType.ERROR);
      }
      return retVal;
    }
  }


  [DataContract]
  public class SpeciesWebInfo
  {
    [DataMember]
    public string Name { get; set; }
    [DataMember]
    public string Comment { get; set; }
    [DataMember]
    public string Confusion { get; set; }

    [DataMember]
    public bool Show { get; set; }
    public SpeciesWebInfo(string name, string comment, string confusion)
    {
      Name = name;
      Comment = comment;
      Confusion = confusion;
      Show = false;
    }
  }

  [DataContract]
  public class WebReportDataJson
  {
    [DataMember]
    public string PageName { get; set; } = "";
    [DataMember]
    public string LocationName { get; set; } = "";
    [DataMember]
    public string Author { get; set; } = "";

    [DataMember]
    public string Weather { get; set; } = "";

    [DataMember]
    public string TimeSpan { get; set; } = "";

    [DataMember]
    public string LocationDescription { get; set; } = "";

    [DataMember]
    public string Method { get; set; } = "";

    [DataMember]
    public string Definitions { get; set; } = "";


    [DataMember]
    public string Template { get; set; } = "";

    [DataMember]
    public string WavFolder { get; set; } = "";

    [DataMember]
    public string Comment { get; set; } = "";

    [DataMember]
    public string ImgLandscape { get; set; } = "";

    [DataMember]
    public string ImgPortrait { get; set; } = "";

    [DataMember]
    List<SpeciesWebInfo> Species { get; set; } = new List<SpeciesWebInfo>();

    public WebReportDataJson()
    {
      init();
    }

    private void init()
    {
      PageName = "Name der Webseite";
      LocationName = "Aufnahmeort";
      Author = "Namen einfügen";
      Weather = "Beschreibung der Witterungsbedingungen";
      TimeSpan = "";
      LocationDescription = "kurze Beschreibung des Aufnahmeortes";
      Template = "Name der Vorlagendatei (für Weseite)";
      Comment = "Kommentar zur Aufnahme";
      WavFolder = "";
      Method = "Zur Auswertung werden die Aufnahmen einem von der Universität Edinburgh entwickelten KI-Modell (batdetect2) zugeführt. Die KI erkennt die Ortungsrufe in den Aufnahmen und ordnet sie einer Fledermausart zu. Für die Güte der Aussage wird ein Wahrscheinlichkeitswert angegeben. Alle Zuordnungen mit einem zu geringen Wahrscheinlichkeitswert werden verworfen (In der Tabelle mit \"?\" gekennzeichnet).\r\n\r\nAnschließend wird die automatische Auswertung stichprobenartig manuell überprüft. Als Artnachweis werden ausschließlich manuell geprüfte Aufnahmen angesehen, die sämtliche Kriterien für einen Artnachweis der Broschüre „Bestimmung von Fledermausrufaufnahmen und Kriterien für die Wertung von akustischen Artnachweisen des Bayrischen Landesamt für Umwelt Teil 1 und Teil 2.“ erfüllen.";
      Species = new List<SpeciesWebInfo>();
      Species.Add(new SpeciesWebInfo("BBAR", "", "Typ A: charakteristisch\r\nTyp B: MDAU (sozial)"));
      Species.Add(new SpeciesWebInfo("ENIL", "", ""));
      Species.Add(new SpeciesWebInfo("ESER", "", "qcf: VMUR, NLEI\r\nfm-qcf: VMUR, NLEI, NNOC, ENIL\r\nfm: VMUR, NLEI, NNOC, ENIL"));
      Species.Add(new SpeciesWebInfo("MALC", "", ""));
      Species.Add(new SpeciesWebInfo("MBEC", "", ""));
      Species.Add(new SpeciesWebInfo("MBRA", "", ""));
      Species.Add(new SpeciesWebInfo("MDAS", "", ""));
      Species.Add(new SpeciesWebInfo("MDAU", "", "kurze Rufe ( < 3,5 ms) : MDAS, MMYS, MMYO\r\nmittellange Rufe (3,5 - 6 ms): MDAS, MBART, MBEC, MMYO"));
      Species.Add(new SpeciesWebInfo("MEMA", "", "kurz(1.8 - 3.5 ms): MBART, MBEC\r\nmittellang (3.5 - 6 ms): MALC, MBART, MBEC "));
      Species.Add(new SpeciesWebInfo("MDAS", "", ""));
      Species.Add(new SpeciesWebInfo("MMYO", "", "kurze Rufe (2,5 - 3,5 ms): MDAU\r\nmittellange Rufe ^(3,5 - 6): MDAU, MDAS, MNAT"));
      Species.Add(new SpeciesWebInfo("MMYS", "", "MDAU, MDAS, MALC, MBEC, MEMA"));
      Species.Add(new SpeciesWebInfo("MNAT", "", "kurze Rufe (<3,5ms): keine\r\nmittellang: (3,5 -  6ms); MMYO\r\nlang: MBEC, MMYO"));
      Species.Add(new SpeciesWebInfo("MOXY", "", ""));
      Species.Add(new SpeciesWebInfo("MSCH", "", ""));
      Species.Add(new SpeciesWebInfo("NLAS", "", ""));
      Species.Add(new SpeciesWebInfo("NLEI", "", "qcf: VMUR, NNOC\r\nfm-qcf: VMUR, NNOC, ESER (nicht bestimmbar)\r\nfm:  VMUR, NNOC, ESER, ENIL (nicht bestimmbar)"));
      Species.Add(new SpeciesWebInfo("NNOC", "", "qcf: VMUR, NLEI\r\nfm-qcf: VMUR, NLEI, ESER (teils bestimmbar)\r\nfm:  VMUR, NLEI, ESER, ENIL (nicht bestimmbar)"));
      Species.Add(new SpeciesWebInfo("PKUH", "", "PKUH (Ortungsrufe identisch), PPIP, HSAV"));
      Species.Add(new SpeciesWebInfo("PNAT", "", ""));
      Species.Add(new SpeciesWebInfo("PPIP", "", "PNAT, PKUH, PPYG"));
      Species.Add(new SpeciesWebInfo("PKUH", "", ""));
      Species.Add(new SpeciesWebInfo("PPYG", "", "PPIP"));
      Species.Add(new SpeciesWebInfo("PAUR", "", "BBAR, Nahordnung Nyctaloid"));
      Species.Add(new SpeciesWebInfo("PAUS", "", "BBAR, Nahordnung Nyctaloid"));
      Species.Add(new SpeciesWebInfo("PPYG", "", "PPIP"));
      Species.Add(new SpeciesWebInfo("RFER", "", ""));
      Species.Add(new SpeciesWebInfo("RHIP", "", ""));
      Species.Add(new SpeciesWebInfo("VMUR", "", ""));
      Species.Add(new SpeciesWebInfo("Nyctaloid", "", ""));
      Species.Add(new SpeciesWebInfo("Myotis", "", ""));
      Species.Add(new SpeciesWebInfo("Pipistrellus", "", ""));
      Species.Add(new SpeciesWebInfo("Plecotus", "", ""));
    }

    public SpeciesWebInfo? findSpecies(string spec)
    {
      SpeciesWebInfo? retVal = null;
      foreach (SpeciesWebInfo s in Species)
      {
        if (spec == s.Name)
        {
          retVal = s;
          break;
        }
      }
      return retVal;
    }

    public void save(string name)
    {
      try
      {
        using (StreamWriter file = new StreamWriter(name))
        {
          using (MemoryStream stream = new MemoryStream())
          {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(WebReportDataJson));
            ser.WriteObject(stream, this);
            StreamReader sr = new StreamReader(stream);
            stream.Seek(0, SeekOrigin.Begin);
            string str = sr.ReadToEnd();
            file.Write(JsonHelper.FormatJson(str));
            file.Close();
            DebugLog.log("Web report entries saved to '" + name + "'", enLogType.INFO);
          }
        }
      }
      catch (Exception e)
      {
        DebugLog.log("failed to write web report data file:" + name + ": " + e.ToString(), enLogType.ERROR);
      }
    }

    public static WebReportDataJson? load(string name)
    {
      WebReportDataJson? retVal;
      FileStream?  file = null;
      try
      {
        DebugLog.log("try to load:" + name, enLogType.DEBUG);
        if (File.Exists(name))
        {
          using (file = new FileStream(name, FileMode.Open, FileAccess.Read))
          {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(WebReportDataJson));
            retVal = (WebReportDataJson?)ser.ReadObject(file);
            if (retVal == null)
              DebugLog.log("web report entry file not well formed!", enLogType.ERROR);
            else
            {
              if (retVal.Method == null)
                retVal.Method = "";
              if (retVal.Definitions == null)
                retVal.Definitions = "";
            }
          }
        }
        else
        {
          DebugLog.log("load failed", enLogType.DEBUG);
          retVal = new WebReportDataJson();
          retVal.init();
          retVal.save(name);
        }
      }
      catch (Exception e)
      {
        DebugLog.log("failed to read config file : " + name + ": " + e.ToString(), enLogType.ERROR);
        retVal = null;
      }
      finally
      {
        if (file != null)
          file.Close();
      }
      return retVal;
    }
  }

  /// <summary>
  /// list item for activity data of one day
  /// </summary>
  public class DailyActivity
  {
    public DailyActivity(DateTime date, int ticksPerHour) 
    {
      int cnt = 24 * ticksPerHour;
      Counter = new List<int>(cnt);
      for (int i = 0; i < cnt; i++)
        Counter.Add(0);
      Date = date;
      TotalCalls = 0;
      Latitude = 0;
      Longitude = 0;
      MaxCount = 0;
    }

    public List<int> Counter { get; }
    public DateTime Date { get; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int TotalCalls { get; set; }
    public int MaxCount { get; set; }
  }


  [DataContract]
  public class ExportDataItem
  {
    [DataMember]
    public string SpeciesLocal { get; set; } = "";
    [DataMember]
    public string SpeciesLatin { get; set; } = "";
    [DataMember]
    public string Date { get; set; } = "";
    [DataMember]
    public double Temperature { get; set; }
    [DataMember]
    public double Humidity { get; set; }
    [DataMember]
    public double Longitude { get; set; }
    [DataMember]
    public double Latitude { get; set; }
    [DataMember]
    public string Comment { get; set; } = "";
    [DataMember]
    public string Name { get; set; } = "";
    [DataMember]
    public string Location { get; set; } = "";
    [DataMember]
    public string PathToWav { get; set; } = "";
    [DataMember]
    public string PathToPng { get; set; } = "";
  }

  /// <summary>
  /// container for export data to external portals (iNaturalist, Naturgucker, ...)
  /// </summary>
  [DataContract]
  public class ExportDataJson
  {
    const string MULIBASE_TEMPLATE = "MultiBaseCS_Importvorlage_Beobachtungen.csv";
    public ExportDataJson()
    {
      DocumentFiles = new List<ExportDataItem>();
    }

    [DataMember]
    public int SchemaVersion { get; set; } = 1;

    [DataMember]
    public List<ExportDataItem> DocumentFiles { get; set; }

    public void save(string name, enPlatform platform)
    {
      try
      {
        adjustData(platform);
        StreamWriter file = new StreamWriter(name);
        MemoryStream stream = new MemoryStream();
        DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(ExportDataJson));
        ser.WriteObject(stream, this);
        StreamReader sr = new StreamReader(stream);
        stream.Seek(0, SeekOrigin.Begin);
        string str = sr.ReadToEnd();
        file.Write(JsonHelper.FormatJson(str));
        file.Close();
        DebugLog.log("export dats (json) saved to '" + name + "'", enLogType.INFO);
      }
      catch (Exception e)
      {
        DebugLog.log("failed to write export data:" + name + ": " + e.ToString(), enLogType.ERROR);
      }
    }

    public void saveAsCsv(string name, bool append)
    {
      try
      {
        Csv csv = new Csv();
        bool createNew = !append;
        if (append)
        {
          if (File.Exists(name))
            csv.read(name,";", true);
          else
            createNew = true;
        }
        if (createNew)
        {
          string template = Path.Combine(AppParams.AppDataPath,"dat", MULIBASE_TEMPLATE);
          csv.read(template,";",true);
        }
        foreach (ExportDataItem it in DocumentFiles)
        {
          csv.addRow();
          int row = csv.RowCnt;
          csv.setCell(row, "Art", it.SpeciesLatin);
          csv.setCell(row, "Datum", it.Date);
          csv.setCell(row, "Nachweistyp", "Akustik: Detektor (Dauererfassung Boden)");
          csv.setCell(row, "EPSG", 4326);
          csv.setCell(row, "X", it.Longitude);
          csv.setCell(row, "Y", it.Latitude);
          csv.setCell(row, "Fundort", it.Location);
          csv.setCell(row, "Beobachter", it.Name);
          csv.setCell(row, "Bestimmer", it.Name);
          csv.setCell(row, "Bemerkung_1", it.Comment);
          csv.setCell(row, "Bemerkung_2", "Belegaufnahme: " +  Path.GetFileName(it.PathToWav));
          csv.setCell(row, "Toleranz", "genau bis 100m");
        }
        csv.saveAs(name, true);
      }
      catch (Exception e)
      {
        DebugLog.log($"failed to write export data: {name} {e}", enLogType.ERROR);
      }
    }

    void adjustData(enPlatform platform)
    {
      switch (platform)
      {
        case enPlatform.INATURALIST:
          {
            foreach (ExportDataItem it in DocumentFiles)
            {
              it.SpeciesLatin = it.SpeciesLatin.Replace("Eptesicus", "Cnephaeus");
              it.SpeciesLatin = it.SpeciesLatin.Replace("Plecotus auritus et austriacus", "Plecotus");
              it.SpeciesLatin = it.SpeciesLatin.Replace("Myotis mystacinus et brandtii", "Myotis");
              if (it.Temperature >= 99)
                it.Temperature = 0.0;
            }
          }
          break;
        case enPlatform.MULTIBASE:
          break;
      }
    }

    public static void exportEvaluation(DirectoryInfo dir, string subDirEval, string subsubDirWav, bool append)
    {
      DirectoryInfo[] subDirs = dir.GetDirectories();
      foreach (DirectoryInfo d in subDirs)
      {
        if (d.Name == subsubDirWav)
        {
          string exportPath = AppParams.AppParamsPath;
          ExportDataJson? exp = App.Model.SumReport.getListOfDocumentRecordings(d.FullName, ref exportPath);
          if (exp != null)
          {
            string expName = Path.Combine(exportPath, "exp_multibase.csv");
            exp.saveAsCsv(expName, append);
          }
        }
      }

    }

    public static void exportRecursive(string path, string subDirEval, string subsubDirWav, ref bool append)
    {
      DirectoryInfo startDir = new DirectoryInfo(path);
      DirectoryInfo[] subDirs = startDir.GetDirectories();
      foreach(DirectoryInfo dir in subDirs)
      {
        if (dir.Name == subDirEval)
        {
          exportEvaluation(dir, subDirEval, subsubDirWav, append);
          append = true;
        }
        else
          exportRecursive(dir.FullName, subDirEval, subsubDirWav, ref append);
      }
    }


  }

  /// <summary>
  /// item for a list of mean activities per species
  /// </summary>
  [DataContract]
  public class ActivityItem
  {
    [DataMember]
    public string Species { get; set; }
    
    [DataMember]
    public double Activity { get; set; }

    public ActivityItem(string species, double activity)
    {
      Species = species;
      Activity = activity;
    }
  }

  /// <summary>
  /// summary of activities data  over a period of time
  /// </summary>
  public class ActivityData
  {
    public ActivityData(int ticksPerHour)
    {
      Days = new List<DailyActivity>();
      TicksPerHour = ticksPerHour;
      TotalCalls = 0;
      DaysWithData = 0;
    }
    public List<DailyActivity> Days { get; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int TicksPerHour { get; }
    public DateTime StartDate{ get; set; }  
    public DateTime EndDate { get; set; }
    public int DaysWithData { get; set; }
    public int TotalCalls { get; set; }
    /// <summary>
    /// maximum count value for class
    /// </summary>
    public int MaxCount { get; set; }
    public void Add(DailyActivity activity)
    {
      Days.Add(activity);
    }

    public int find(DateTime day)
    {
      int retVal = -1;
      for(int i = 0; i <  Days.Count; i++)
      {
        if(day.Date == Days[i].Date.Date)
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }

    public float calcMeanValue()
    {
      float sum = 0;
      int countEvents = 0;
      float meanValue = 0;
      for (int i = 0; i < Days.Count; i++)
      {
        for (int j = 0; j < Days[i].Counter.Count; j++)
        {
          if (Days[i].Counter[j] > 0)
          {
            sum += Days[i].Counter[j];
            countEvents++;
          }
        }
      }
      if (countEvents == 0)
        countEvents++;
      meanValue = sum / (float)countEvents;
      return meanValue;
    }


    public double getMeanActivity()
    {
      int countEvents = 0;
      int countTicks = 0;
      for (int i = 0; i < Days.Count; i++)
      {
        for (int j = 0; j < Days[i].Counter.Count; j++)
        {
          if (Days[i].Counter[j] > 0)
            countEvents++;
          countTicks++;
        }
      }
      return (double)countEvents / countTicks;
    }
  }

  /// <summary>
  /// a class to create a sumarized report over multiple projects for a specified time period
  /// </summary>
  public class SumReport
  {
    public const int CNT_BEST_FILES = 10;
    private Csv _rep;
    private string _rootDir ="";
    private List<ReportListItem> _reports;
    private List<SumItem> _totalSum;
    private ActivityItem? _currActivityItem;

    private DateTime _start;
    private DateTime _end;
    private enPeriod _period;
    private string _dstDir = "";
    private string _expression = "";
    private dlgShowActivityDiag? _showActivityData = null;
    private string _bmpName = "";
    private ModelParams? _modelParams;
    private string _reportName ="";
    private List<SpeciesInfos> _species = new List<SpeciesInfos>();
    private SpeciesInfos? _currSpecies = null;

    private List<SpeciesRecordingItem> _bestFilesCurSpec = new List<SpeciesRecordingItem>();
    private Query? _qryBestOf;
    private bool _withQuery = false;
    private int _classWidthMin;

    public SumReport()
    {
      _rep = new Csv(true);
      _reports = new List<ReportListItem>();
      _totalSum = new List<SumItem>();
    }

    public void createCsvReportAsync(DateTime start, DateTime end, enPeriod period, string rootDir, string dstDir, string reportName,
                         List<SpeciesInfos> species, string expression, ModelParams modelParams)
    {
      _start = start;
      _end = end;
      _period = period;
      _rootDir = rootDir;
      _dstDir = dstDir;
      _expression = expression;
      _reportName = reportName;
      _species = species;
      _modelParams = modelParams;

      Thread t = new Thread(createCsvReportSync);
      t.Start();
    }

    /// <summary>
    /// main function to create a summarized report in csv format
    /// </summary>
    /// <param name="start">start time</param>
    /// <param name="end">end time</param>
    /// <param name="period">granularity of time</param>
    /// <param name="rootDir">root dir to start search for projects</param>
    public void createCsvReportSync()
    {
      DebugLog.log("start generation of sum report", enLogType.INFO);
      initDirTree(_rootDir, enModel.BAT_DETECT2);
      _rep = new Csv(true);
      string[] header = { Cols.DATE, Cols.DAYS, Cols.LAT, Cols.LON, Cols.TEMP_MIN, Cols.TEMP_MAX, Cols.HUMID_MIN, Cols.HUMID_MAX };
      _rep.initColNames(header, true);
      _totalSum.Clear();
      foreach (SpeciesInfos sp in _species)
        _totalSum.Add(new SumItem(sp.Abbreviation, 0));

      SumReportItem item;
      DateTime date = _start;
      while (date < _end)
      {
        int days = calcDays(date, _end, _period);
        item = getSums(date, days,  _expression);

        int nrCalls = 0;
        foreach (SumItem it in item.SpecList)
        {
          SumItem? t = SumItem.find(it.Species, _totalSum, true);
          if (t != null)
          {
            t.Count += it.Count;
            nrCalls += it.Count;
          }
        }
        if (nrCalls > 0)
          addEntryToCsvReport(item);

        date = incrementDate(date, _period);
      }

      _rep.addRow();
      _rep.addRow();
      _rep.setCell(_rep.RowCnt, Cols.DATE, "Sum Total");
      foreach (SumItem it in _totalSum)
      {
        if (it.Count <= 0)
          _rep.removeCol(it.Species);
        else
          _rep.setCell(_rep.RowCnt, it.Species, it.Count);
      }

      if (Directory.Exists(_dstDir))
      {
        string fileName = Path.Combine(_dstDir, _reportName);
        _rep.saveAs(fileName);
      }
      else

        DebugLog.log("unable to save sum report, directory does not exist: " + _rootDir, enLogType.ERROR);
    }

    public ExportDataJson? getListOfDocumentRecordings(string path, ref string evaluationPath)
    {
      if (string.IsNullOrEmpty(path))
        return null;

      DirectoryInfo dir = new DirectoryInfo(path);

      // retrieve information shared between all recordings
      DirectoryInfo? parentDir = dir.Parent;
      string Name = "";
      string Location = "";
      if (parentDir != null)
      {
        evaluationPath = parentDir.FullName;
        string repName = Path.Combine(parentDir.FullName, "formular.json");
        WebReportDataJson? repData = WebReportDataJson.load(repName);
        if (repData != null)
        {
          Name = repData.Author;
          Location = repData.LocationName;
        }
      }

      // retrieve individual informations
      FileInfo[] files = dir.GetFiles("*.wav");
      ExportDataJson retVal = new ExportDataJson();
      foreach (FileInfo file in files)
      {
        ExportDataItem item = new ExportDataItem();
        int pos1 = file.Name.IndexOf('_');
        item.PathToWav = file.FullName;
        item.PathToPng = file.FullName.ToLower().Replace(".wav",".png");
        item.Location = Location;
        item.Name = Name;
        string abbrSpec = file.Name.Substring(0, pos1);
        SpeciesInfos spec = SpeciesInfos.findAbbreviation(abbrSpec, App.Model.SpeciesInfos);
        if (spec != null)
        {
          item.SpeciesLatin = spec.Latin;
          item.SpeciesLocal = spec.Local;
        }
        else
        {
          item.SpeciesLatin = abbrSpec;
          item.SpeciesLocal = abbrSpec;
        }
        BatRecord rec = PrjMetaData.retrieveMetaData(file.FullName, enMetaData.AUTO);
        if (rec != null)
        {
          string[] pos = rec.GPS.Position.Split(' ');
          if (pos.Length == 2)
          {
            double lat, lon = 0.0;
            bool ok1 = double.TryParse(pos[0], NumberStyles.Any, CultureInfo.InvariantCulture, out lat) &&
                      double.TryParse(pos[1], NumberStyles.Any, CultureInfo.InvariantCulture, out lon);
            if (ok1)
            {
              item.Latitude = lat;
              item.Longitude = lon;
            }
          }
          bool ok = double.TryParse(Utils.removeNonNumerics(rec.Temparature, true, true), NumberStyles.Any, CultureInfo.InvariantCulture, out double temp);
          if (ok)
            item.Temperature = temp;
          ok = double.TryParse(Utils.removeNonNumerics(rec.Humidity, true), NumberStyles.Any, CultureInfo.InvariantCulture, out double humid);
          if (ok)
            item.Humidity = humid;
          item.Date = rec.DateTime;
        }
        else
        {
          DebugLog.log($"no meta data found for file {item.PathToWav}", enLogType.WARNING);
        }
        retVal.DocumentFiles.Add(item);
      }
      return retVal;
    }

    void createActivityDiagSync()
    {
      try
      {
        DebugLog.log("start creating activity diagram...", enLogType.INFO);
        initDirTree(_rootDir, enModel.BAT_DETECT2);

        DateTime date = _start;
        int ticksPerHour = 60 / _classWidthMin;
        bool addLine = false;
        ActivityData retVal = new ActivityData(ticksPerHour);
        retVal.StartDate = _start.AddDays(-1); ;
        retVal.EndDate = _end;
        double latitude = 0;
        double longitude = 0;

        if (_withQuery && _currSpecies != null)
        {
          ModelParams modelParams = App.Model.DefaultModelParams[App.Model.getModelIndex(AppParams.Inst.DefaultModel)];
          string qryName = Path.Combine(_dstDir, _currSpecies.Abbreviation);
          _qryBestOf = new Query(qryName, _rootDir, _dstDir, "", modelParams, App.Model.DefaultModelParams.Length);
          _qryBestOf.createQueryFile();
        }

        while (date < _end)
        {
          DailyActivity dailyActivity = new DailyActivity(date, ticksPerHour);
          int days = calcDays(date, _end, _period);

          bool cont = gatherDailyActivity(date, days, _expression, dailyActivity, out bool addedLine);
          if (dailyActivity.TotalCalls > 0)
          {
            retVal.DaysWithData++;
            latitude += dailyActivity.Latitude;
            longitude += dailyActivity.Longitude;
            retVal.TotalCalls += dailyActivity.TotalCalls;
            if (dailyActivity.MaxCount > retVal.MaxCount)
              retVal.MaxCount = dailyActivity.MaxCount;
          }
          // after first line was found continue to add lines, even without having data
          if (addedLine)
            addLine = true;
          date = incrementDate(date, _period);
          if (addLine)
            retVal.Add(dailyActivity);
        }
        if (retVal.DaysWithData > 0)
        {
          retVal.Latitude = latitude / retVal.DaysWithData;
          retVal.Longitude = longitude / retVal.DaysWithData;
        }
        if (_withQuery)
          _qryBestOf?.writeQueryFile();

        _showActivityData?.Invoke(retVal, Path.Combine(_dstDir, _bmpName), _classWidthMin);

        if (_currSpecies != null)
          _currActivityItem = new ActivityItem(_currSpecies.Abbreviation, retVal.getMeanActivity());
      }
      catch (Exception ex)
      {
        DebugLog.log($"{ex}", enLogType.ERROR);
      }
    }

    public void createActivityDiagAsync(DateTime start, DateTime end, enPeriod period, string rootDir, string dstDir, ModelParams modelPars, string expression, string bmpName, dlgShowActivityDiag dlgShowHeatMap, int classWidthMin)
    {
      _start = start;
      _end = end;
      _period = period;
      _rootDir = rootDir;
      _dstDir = dstDir;
      _expression = expression;
      _showActivityData = dlgShowHeatMap;
      _bmpName = bmpName;
      _modelParams = modelPars;
      _withQuery = false;
      _classWidthMin = classWidthMin;

      Thread t = new Thread(createActivityDiagSync);
      t.Start();

    }

    public ActivityItem? createActivityDiagSync(DateTime start, DateTime end, enPeriod period, string rootDir, string dstDir, ModelParams modelPars, string expression, string bmpName, dlgShowActivityDiag dlgShowHeatMap, bool withQuery)
    {
      _start = start;
      _end = end;
      _period = period;
      _rootDir = rootDir;
      _dstDir = dstDir;
      _expression = expression;
      _showActivityData = dlgShowHeatMap;
      _bmpName = bmpName;
      _modelParams = modelPars;
      _withQuery = withQuery;
       createActivityDiagSync();
      return _currActivityItem;
    }


    void createActivityPNG(ActivityData data, string bmpName, int classWidthMin)
    {
      if (_currSpecies == null)
        return;
      ActivityDiagram diagram = new ActivityDiagram(App.Model.ColorTable);
      System.Drawing.Bitmap bmp = diagram.createPlot(data, $"Aktivität {_currSpecies.Local}", enActivityStyle.RECT_ACTIVITY, 20, false, true, true, true, 0, classWidthMin);
      try
      {
        BitmapImage bitmapimage = new BitmapImage();
        using (MemoryStream memory = new MemoryStream())
        {
          bmp.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
          memory.Position = 0;
          bitmapimage.BeginInit();
          bitmapimage.StreamSource = memory;
          bitmapimage.CacheOption = BitmapCacheOption.OnLoad;
          bitmapimage.EndInit();

        }
        diagram.saveBitMap(bmpName);
      }
      catch (Exception ex)
      {
        DebugLog.log($"unable to create activity diagram: {_bmpName}" + ex.ToString(), enLogType.ERROR);
      }
    }

    public void createSummaryAsync(DateTime start, DateTime end, enPeriod period, string rootDir, string dstDir, ModelParams modelPars, string expression, string reportName)
    {
      _start = start;
      _end = end;
      _period = period;
      _rootDir = rootDir;
      _dstDir = dstDir;
      _expression = expression;
      _modelParams = modelPars;
      _withQuery = false;
      _reportName = reportName;

      Thread t = new Thread(createSummarySync);
      t.Start();

    }

    public void createSummarySync()
    {
      //      string header = "Date;Latitude;Longitude;Location;Species";
      string header = "Art;Datum;Beobachter;Bestimmer;Fundort;X;Y;EPSG;Nachweistyp";
      Csv rep = new Csv(header);
      DebugLog.log("start creation of summary report...", enLogType.INFO);
      initDirTree(_rootDir, enModel.BAT_DETECT2);
      DateTime date = _start;
      
      foreach(ReportListItem report in _reports)
      {
        SumReportItem item = getSums(_start, _end, _expression, report);
        foreach (SumItem it in item.SpecList)
        {
          if ((it.Species == "?") || (it.Species.ToLower() == "social"))
            continue;
          // social calls (SOC_xxx) are an evidence of the species, but only one row per species
          string species = SpeciesInfos.getBaseSpecies(it.Species);
          if (SpeciesInfos.isSocial(it.Species) &&
              item.SpecList.Exists(x => (x.Species.ToLower() == species.ToLower()) && (x.Count > 0)))
            continue;
          rep.addRow();
          int row = rep.RowCnt;
          /*
          rep.setCell(row, "Latitude", item.Latitude);
          rep.setCell(row, "Longitude", item.Longitude);
          rep.setCell(row, "Date", date.ToString());
          rep.setCell(row, "Species", it.Species);
          rep.setCell(row, "Location", item.Location);
          */
          if((species == "PAUR") || (species == "PAUS"))
            rep.setCell(row, "Art", "Plecotus");
          else if ((species == "MBRA") || (species == "MMYS"))
            rep.setCell(row, "Art", "Mbart");
          else
            rep.setCell(row, "Art", species);
          rep.setCell(row, "Datum", item.Date.ToString("dd.MM.yyyy"));
          rep.setCell(row, "Beobachter", item.CreatedBy);
          rep.setCell(row, "Bestimmer", item.CreatedBy);
          rep.setCell(row, "Fundort", item.Location);
          rep.setCell(row, "X", item.Longitude);
          rep.setCell(row, "Y", item.Latitude);
          rep.setCell(row, "EPSG", 4326);
          rep.setCell(row, "Nachweistyp", "akustisch");
        }

      }
      rep.saveAs(Path.Combine(_dstDir, _reportName));
    }

    public SumReportJson createWebReport(DateTime start, DateTime end, enPeriod period, string rootDir, string dstDir, string reportName,
                         string expression, ModelParams modelPars, int classWidthMin, bool includeActivityDiags)
    {
      SumReportJson retVal = new SumReportJson();
      _modelParams = modelPars;
      initDirTree(rootDir, enModel.BAT_DETECT2);
      _classWidthMin = classWidthMin;
      DateTime date = start;
      while (date < end)
      {
        int days = calcDays(date, end, period);
        SumReportItem item = getSums(date, days, expression);

        int nrCalls = 0;
        foreach (SumItem it in item.SpecList)
        {
          nrCalls += it.Count;
        }
        if (nrCalls > 0)
          retVal.Days.Add(item);

        date = incrementDate(date, period);
      }
      retVal.Species = getSpeciesInReport(retVal.Days);
      retVal.Activities.Clear();

      if (includeActivityDiags)
      {
        foreach (string s in retVal.Species)
        {
          if (SpeciesInfos.isSocial(s))
            continue;
          SpeciesInfos si = SpeciesInfos.findAbbreviation(s, App.Model.SpeciesInfos);
          if (si != null)
          {
            _currSpecies = si;
            _bestFilesCurSpec = new List<SpeciesRecordingItem>();
            ActivityItem? it = App.Model.SumReport.createActivityDiagSync(start, end, period, rootDir, dstDir, modelPars, $"SpeciesMan == \"{s}\"", $"activity_{s}.png", createActivityPNG, true);
            if(it != null)
              retVal.Activities.Add(it);
          }
        }
      }
      return retVal;
    }

    public static int calcDays(DateTime date, DateTime end, enPeriod period)
    {
      int days = 0;
      bool exit = false;
      int oldMonth = date.Month;
      while ((date < end) && !exit)
      {
        days++;
        date = date.AddDays(1);
        switch (period)
        {
          case enPeriod.DAILY:
            if (days >= 1)
              exit = true;
            break;
          case enPeriod.WEEKLY:
            if (days >= 7)
              exit = true;
            break;

          case enPeriod.MONTHLY:
            if (oldMonth != date.Month)
              exit = true;
            break;
        }
      }
      return days;
    }

    public static DateTime incrementDate(DateTime date, enPeriod period)
    {
      switch (period)
      {
        case enPeriod.DAILY:
          date = date.AddDays(1);
          break;
        case enPeriod.WEEKLY:
          date = date.AddDays(7);
          break;

        case enPeriod.MONTHLY:
          {
            int oldMonth = date.Month;
            while (oldMonth == date.Month)
              date = date.AddDays(1);
          }
          break;
      }
      return date;
    }


    void crawlDirTree(DirectoryInfo dir, enModel model)
    {
      if(_modelParams == null)
        return;

      foreach (DirectoryInfo subDir in dir.GetDirectories())
      {
        crawlDirTree(subDir, model);
        ProcessSubDir(model, subDir);
      }
      ProcessSubDir(model, dir);
    }


    private void ProcessSubDir(enModel model, DirectoryInfo subDir)
    {
      string reportFile = Project.containsReport(subDir, model, _modelParams!, out string summaryName);
      if (reportFile != "")
      {
        Csv csv = new Csv();
        csv.read(reportFile, AppParams.CSV_SEPARATOR, true);
        string colName = (reportFile.IndexOf("summary") >= 0) ? "Date" : Cols.REC_TIME;
        findStartEnd(csv, colName, out string startDateStr, out string endDateStr);
        DateTime startDate = new DateTime();
        DateTime endDate = new DateTime();
        bool ok_s;
        bool ok_e = false;
        try
        {
          ok_s = DateTime.TryParseExact(startDateStr, AppParams.REPORT_DATETIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out startDate);
          if (!ok_s)
            ok_s = DateTime.TryParseExact(startDateStr, AppParams.REPORT_DATETIME_FORMAT2, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out startDate);
          if (!ok_s)
            ok_s = DateTime.TryParseExact(startDateStr, AppParams.REPORT_DATETIME_FORMAT3, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out startDate);

          ok_e = DateTime.TryParseExact(endDateStr, AppParams.REPORT_DATETIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out endDate);
          if (!ok_e)
            ok_e = DateTime.TryParseExact(endDateStr, AppParams.REPORT_DATETIME_FORMAT2, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out endDate);
          if (!ok_e)
            ok_e = DateTime.TryParseExact(endDateStr, AppParams.REPORT_DATETIME_FORMAT3, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out endDate);
        }
        catch
        {
          ok_s = false;
        }
        if (!ok_s || !ok_e)
          DebugLog.log($"unrecognized date format in {reportFile}:  {startDateStr} and/or {endDateStr}", enLogType.ERROR);

        ReportListItem rec = new ReportListItem
        {
          ReportName = reportFile,
          SummaryName = summaryName,
          PrjDir = subDir.FullName,
          StartDate = startDate,
          EndDate = endDate
        };
        _reports.Add(rec);
      }
    }

    private static void findStartEnd(Csv csv, string colName, out string start, out string end)
    {
      DateTime dStart =  DateTime.MaxValue;
      DateTime dEnd = DateTime.MinValue;
      
      for(int row = 2; row <= csv.RowCnt; row++)
      {
        DateTime d = csv.getCellAsDate(row, colName);
        if ((d > DateTime.MinValue) && (d < dStart))
          dStart = d;
        if ((d > DateTime.MinValue) && (d > dEnd))
          dEnd = d;
      }
      start = dStart.ToString(AppParams.REPORT_DATETIME_FORMAT2);
      end = dEnd.ToString(AppParams.REPORT_DATETIME_FORMAT2);
    }

    private bool gatherDailyActivity(DateTime start, int days, string expression, DailyActivity dailyActivity, out bool addedLine)
    {
      bool retVal = true;
      addedLine = false;
      DateTime end = start.AddDays(days);
      dailyActivity.TotalCalls = 0;
      foreach (ReportListItem rep in _reports)
      {
        if (Utils.overLap(rep.StartDate.Ticks, rep.EndDate.Ticks, start.Ticks, end.Ticks))
        {

          Analysis analysis = new Analysis(false, enModel.BAT_DETECT2);
          analysis.read(rep.ReportName, App.Model.DefaultModelParams, enMetaData.AUTO);
          FilterItem filter = new FilterItem(-1, "query", expression.Replace('\n', ' '));

          if (analysis.Files.Count == 0)
          {
            MessageBoxResult res = System.Windows.MessageBox.Show(BatInspector.Properties.MyResources.QueryReportMissing, BatInspector.Properties.MyResources.Warning, MessageBoxButton.YesNo, MessageBoxImage.Warning);
            retVal = res == MessageBoxResult.Yes;
          }
          else
          {
            foreach (AnalysisFile file in analysis.Files)
            {
              DateTime t = file.RecTime;
              if (!((t.Date >= start) && (t < end)))
                continue;
              if ((dailyActivity.Latitude == 0) && (dailyActivity.Longitude == 0))
              {
                dailyActivity.Latitude = file.getDouble(Cols.LAT);
                dailyActivity.Longitude = file.getDouble(Cols.LON);
              }
              foreach (AnalysisCall call in file.Calls)
              {
                bool match = App.Model.Filter.apply(filter, call,
                              file.getString(Cols.REMARKS), out retVal);
                if (!retVal)
                {
                  DebugLog.log("error parsing query expression: " + expression, enLogType.ERROR);
                  break;
                }
                if (match)
                {
                  int ticksPerHour = dailyActivity.Counter.Count / 24;
                  int idx = file.RecTime.Hour * ticksPerHour + file.RecTime.Minute * ticksPerHour / 60;
                  if (idx < dailyActivity.Counter.Count)
                  {
                    dailyActivity.Counter[idx]++;
                    if(dailyActivity.Counter[idx] > dailyActivity.MaxCount)
                      dailyActivity.MaxCount = dailyActivity.Counter[idx];
                    dailyActivity.TotalCalls++;
                  }
                  else
                    DebugLog.log("SumReport::createHeatMapLine, index error", enLogType.ERROR);
                }
              }

              if (!retVal)
                break;
              if (_withQuery && (_currSpecies != null))
              {
                double score = file.getScore(_currSpecies.Abbreviation);
                if (score > 0.1)
                {
                  string fileName = Path.Combine(rep.PrjDir, AppParams.DIR_WAVS, file.Name);
                  bool add = SpeciesRecordingItem.insert(_bestFilesCurSpec, file.Name, score, out string remove);
                  if (add)
                    _qryBestOf?.addFile(file, rep.PrjDir, AppParams.DIR_WAVS);
                  if (remove != "")
                    _qryBestOf?.removeFile(remove);
                }
              }
            }
            addedLine = true;
            DebugLog.log($"evaluating report {rep.ReportName}  nr of calls: {dailyActivity.TotalCalls}", enLogType.INFO);
          }
        }
      }
      return retVal;
    }


    void initDirTree(string rootDir, enModel model)
    {
      _rootDir = rootDir;
      DirectoryInfo dirInfo = new DirectoryInfo(rootDir);
      _reports.Clear();
      crawlDirTree(dirInfo, model);
    }


    /// <summary>
    /// add entry to sum report
    /// </summary>
    /// <param name="item">report item</param>
    private void addEntryToCsvReport(SumReportItem item)
    {
      string dateStr = item.Date.ToString(AppParams.REPORT_DATE_FORMAT);
      _rep.addRow();
      int row = _rep.RowCnt;
      _rep.setCell(row, Cols.DATE, dateStr);
      _rep.setCell(row, Cols.DAYS, item.Days);
      _rep.setCell(row, Cols.LAT, item.Latitude);
      _rep.setCell(row, Cols.LON, item.Longitude);
      _rep.setCell(row, Cols.TEMP_MIN, item.TempMin);
      _rep.setCell(row, Cols.TEMP_MAX, item.TempMax);
      _rep.setCell(row, Cols.HUMID_MIN, item.HumidityMin);
      _rep.setCell(row, Cols.HUMID_MAX, item.HumidityMax);
      //      int startColTime = _rep.findInRow(1, Cols.T18H);
      foreach (SumItem sc in item.SpecList)
      {
        if (sc.Species != "")
        {
          if (_rep.findInRow(1, sc.Species) == 0)
            _rep.insertCol(_rep.ColCnt + 1, "0", sc.Species);
          _rep.setCell(row, sc.Species, sc.Count);
        }
      }
    }

    private static SumReportItem getSums(DateTime start, DateTime end, string expression, ReportListItem report)
    {
      SumReportItem retVal = new SumReportItem();
      List<SumItem> list = new List<SumItem>();
      double latitude = 0, longitude = 0;
      if (Utils.overLap(report.StartDate.Ticks, report.EndDate.Ticks, start.Ticks, end.Ticks))
      {
        int sumCnt = 0;
        FilterItem filter = new FilterItem(-1, "query", expression.Replace('\n', ' '));
        Analysis analysis = new Analysis(false, enModel.BAT_DETECT2);
        analysis.read(report.ReportName, App.Model.DefaultModelParams, enMetaData.AUTO);
        if (analysis.Files.Count > 0)
        {
          retVal.Date = analysis.Files[0].RecTime;
          foreach (AnalysisFile file in analysis.Files)
          {
            sumCnt++;
            latitude += file.getDouble(Cols.LAT);
            longitude += file.getDouble(Cols.LON);
            DateTime t = file.RecTime;
            if (!((t.Date >= start) && (t < end)))
              continue;
            DebugLog.log($"evaluating report {report.ReportName}", enLogType.INFO);
            foreach (AnalysisCall call in file.Calls)
            {
              bool match = App.Model.Filter.apply(filter, call,
                               file.getString(Cols.REMARKS), out bool ok);
              if (!ok)
              {
                DebugLog.log("error parsing query expression: " + expression, enLogType.ERROR);
                break;
              }
              if (match)
              {
                string spec = call.getString(Cols.SPECIES_MAN);
                SumItem? item = SumItem.find(spec, list, true);
                if (item != null)
                {
                  item.Count++;
                  double temp = call.getDouble(Cols.TEMPERATURE);
                  if (temp < item.TempMin)
                    item.TempMin = temp;
                  if (temp < retVal.TempMin)
                    retVal.TempMin = temp;
                  if (temp > item.TempMax)
                    item.TempMax = temp;
                  if (temp > retVal.TempMax)
                    retVal.TempMax = temp;
                  double humid = call.getDouble(Cols.HUMIDITY);
                  if (humid < item.HumidityMin)
                    item.HumidityMin = humid;
                  if (humid < retVal.HumidityMin)
                    retVal.HumidityMin = humid;
                  if (humid > retVal.HumidityMax)
                    retVal.HumidityMax = humid;
                }
              }
            }
          }
        }
        if (sumCnt > 0)
        {
          latitude /= sumCnt;
          longitude /= sumCnt;
        }
      }
      retVal.Latitude = latitude;
      retVal.Longitude = longitude;
      retVal.SpecList = list;
      Project prj = Project.createFrom(report.PrjDir);
      retVal.Location = prj.Location;
      retVal.CreatedBy = prj.CreatedBy;
      return retVal;
    }

    /// <summary>
    /// calculate sums for all species in the specified period
    /// </summary>
    /// <param name="date"></param>
    /// <param name="days"></param>
    /// <param name="expression">filter expression</param>
    /// <returns></returns>
    private SumReportItem getSums(DateTime date, int days, string expression)
    {
      SumReportItem retVal = new SumReportItem();
      retVal.Date = date;
      DateTime end = date.AddDays(days);
      retVal.Days = days;
      List<SumItem> list = new List<SumItem>();
      double latitude = 0;
      double longitude = 0;
      int sumCnt = 0;
      FilterItem filter = new FilterItem(-1, "query", expression.Replace('\n', ' '));

      foreach (ReportListItem rep in _reports)
      {
        if (Utils.overLap(rep.StartDate.Ticks, rep.EndDate.Ticks, date.Ticks, end.Ticks))
        {
          Analysis analysis = new Analysis(false, enModel.BAT_DETECT2);
          analysis.read(rep.ReportName, App.Model.DefaultModelParams, enMetaData.AUTO);
          if (analysis.Files.Count > 0)
          {
            foreach (AnalysisFile file in analysis.Files)
            {
              sumCnt++;
              latitude += file.getDouble(Cols.LAT);
              longitude += file.getDouble(Cols.LON);
              DateTime t = file.RecTime;
              if (!((t.Date >= date) && (t < end)))
                continue;
              DebugLog.log($"evaluating report {rep.ReportName}", enLogType.INFO);
              foreach (AnalysisCall call in file.Calls)
              {
                bool match = App.Model.Filter.apply(filter, call,
                                 file.getString(Cols.REMARKS), out bool ok);
                if (!ok)
                {
                  DebugLog.log("error parsing query expression: " + expression, enLogType.ERROR);
                  break;
                }
                if (match)
                {
                  string spec = call.getString(Cols.SPECIES_MAN);
                  SumItem? item = SumItem.find(spec, list, true);
                  if (item != null)
                  {
                    item.Count++;
                    double temp = call.getDouble(Cols.TEMPERATURE);
                    if (temp < item.TempMin)
                      item.TempMin = temp;
                    if (temp < retVal.TempMin)
                      retVal.TempMin = temp;
                    if (temp > item.TempMax)
                      item.TempMax = temp;
                    if (temp > retVal.TempMax)
                      retVal.TempMax = temp;
                    double humid = call.getDouble(Cols.HUMIDITY);
                    if (humid < item.HumidityMin)
                      item.HumidityMin = humid;
                    if (humid < retVal.HumidityMin)
                      retVal.HumidityMin = humid;
                    if (humid > retVal.HumidityMax)
                      retVal.HumidityMax = humid;
                  }
                }
              }
            }
          }
        }
      }
      if (_reports.Count > 0)
      {
        Project prj = Project.createFrom(_reports[0].PrjDir);
        retVal.Location = prj.Location;
      }
      if (sumCnt > 0)
      {
        latitude /= sumCnt;
        longitude /= sumCnt;
      }
      retVal.Latitude = latitude;
      retVal.Longitude = longitude;
      retVal.SpecList = list;
      return retVal;
    }


      static int findInList(string s, List<string> list)
    {
      int retVal = -1;
      for (int i = 0; i < list.Count; i++)
      {
        if (list[i] == s)
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }

    public static List<string> getSpeciesInReport(List<SumReportItem> list)
    {
      List<string> retVal = new List<string>();
      foreach (SumReportItem item in list)
      {
        foreach (SumItem spec in item.SpecList)
        {
          if ((findInList(spec.Species, retVal) < 0) && (spec.Count > 0))
            retVal.Add(spec.Species);
        }
      }
      retVal.Sort();
      return retVal;
    }


    public void createMarkdownDoc(SumReportJson rep, string formDataName, List<SpeciesInfos> speciesInfo, string outputName, bool inclActivityDiags)
    {
      WebReportDataJson? formData = WebReportDataJson.load(formDataName);
      if (formData != null)
      {
        try
        {
          TextFile output = new TextFile();
          output.read(formData.Template);

          // head
          output.Replace("%YEAR%", rep.Days[0].Date.Year.ToString());
          output.Replace("%PAGE_NAME%", formData.PageName);
          output.Replace("%AUTHOR%", formData.Author);
          output.Replace("%LOCATION_DESCRIPTION%", formData.LocationDescription);
          output.Replace("%LOCATION_NAME%", formData.LocationName);
          output.Replace("%WEATHER%", formData.Weather);
          output.Replace("%REMARKS%", formData.Comment);
          output.Replace("%IMG_PORTRAIT%", formData.ImgPortrait);
          output.Replace("%IMG_LANDSCAPE%", formData.ImgLandscape);
          if (string.IsNullOrEmpty(formData.TimeSpan))
          {
            DateTime start = new DateTime(2100, 1, 1);
            DateTime end = new DateTime(1900, 1, 1);
            foreach (SumReportItem it in rep.Days)
            {
              if (it.Date < start)
                start = it.Date;
              if (it.Date > end)
                end = it.Date;
            }
            string str = start.ToString("dd.MM.yyyy") + " - " + end.ToString("dd.MM.yyyy") +
                         ", " + rep.Days.Count.ToString() + " Nächte";
            output.Replace("%TIME_SPAN%", str);
          }
          else
            output.Replace("%TIME_SPAN%", formData.TimeSpan);


          // list of detected species
          int i = output.findLine("%SPEC_ABR%");
          if (i >= 0)
          {
            string templateLine = output.getLine(i);
            output.removeLine(i);
            int lineNr = i;
            foreach (string spec in rep.getEvidencedSpecies())
            {
              {
                string line = templateLine;
                SpeciesInfos info = SpeciesInfos.findAbbreviation(spec, speciesInfo);
                if (info != null)
                {
                  line = line.Replace("%SPEC_ABR%", spec);
                  line = line.Replace("%SPEC_LAT%", info.Latin);
                  line = line.Replace("%SPEC_LOC%", info.Local);
                  line = line.Replace("%PERCENT%", rep.getPerCentStr(spec, 1));
                  line = line.Replace("%ACTIVITY%", (rep.getActivityPercentage(spec) * 100.0).ToString("0.#", CultureInfo.InvariantCulture));
                  SpeciesWebInfo? webInfo = formData.findSpecies(spec);
                  line = line.Replace("%COMMENT%", rep.addSocialInfo(spec, webInfo?.Comment, "<br>"));
                  line = line.Replace("%CONFUSION%", webInfo?.Confusion ?? "");
                  output.insert(lineNr, line);
                  lineNr++;
                }
              }
            }
          }

          // list of activity diagrams
          i = output.findLine("%IMG_ACTIVITY%");
          if (i >= 0)
          {
            string templateLine = output.getLine(i);
            output.removeLine(i);
            if (inclActivityDiags)
            {
              int lineNr = i;
              for (int j = 0; j < rep.Activities.Count; j++)
              {
                string imgFile = $"activity_{rep.Activities[j].Species}.png";
                string line = templateLine;
                line = line.Replace("%IMG_ACTIVITY%", imgFile);
                output.insert(lineNr, line);
                lineNr++;
              }
            }
          }

          // list of document recordings
          i = output.findLine("%WAV_SPEC_ABR%");
          if (i >= 0)
          {
            string templateLine = output.getLine(i);
            output.removeLine(i);
            int lineNr = i;
            for (int j = 1; j < rep.Species.Count; j++)
            {
              string line = templateLine;
              string pngFile = findFile(rep.Species[j], formData.WavFolder, AppParams.EXT_IMG);
              string wavFile = findFile(rep.Species[j], formData.WavFolder, AppParams.EXT_WAV);
              if ((pngFile.Length > 1) && (wavFile.Length > 1))
              {
                line = line.Replace("%WAV_SPEC_ABR%", SpeciesInfos.findAbbreviation(rep.Species[j], speciesInfo).Local);
                line = line.Replace("%PNG_NAME%", pngFile); //SpeciesInfos.findAbbreviation(spec, speciesInfo).Local
                line = line.Replace("%WAV_NAME%", wavFile);
                output.insert(lineNr, line);
                lineNr++;
              }
            }
          }

          // header for list of recording days
          i = output.findLine("%REP_SPEC%");
          if (i >= 0)
            output.removeLine(i);

          // list of recording days
          i = output.findLine("%REP_DATE%");
          if (i >= 0)
          {
            DataTable tab = createCallTable(rep);
            string templateLine = output.getLine(i);
            output.removeLine(i);
            int lineNr = i;
            int colCnt = tab.Columns.Count;

            // create table header
            string line = "| ";
            for (int c = 0; c < tab.Columns.Count; c++)
              line += tab.Columns[c].ColumnName + " | ";
            output.insert(lineNr, line);
            lineNr++;

            for (int r = 0; r < tab.Rows.Count; r++)
            {
              line = "| ";
              for (int c = 0; c < tab.Columns.Count; c++)
                line += tab.Rows[r][c].ToString() + " | ";
              output.insert(lineNr, line);
              lineNr++;
            }
          }

          // sums of all species
          i = output.findLine("%REP_SUM%");
          if (i >= 0)
            output.removeLine(i);


          output.saveAs(outputName);
        }
        catch (Exception ex)
        {
          DebugLog.log("failed to create web report: " + ex.ToString(), enLogType.ERROR);
        }
      }
      else
        DebugLog.log("could not load file '" + formDataName + "'", enLogType.ERROR);
    }


    public void createDocument(enDocType docType, SumReportJson rep, string formDataName, List<SpeciesInfos> speciesInfo, string srcDir, string outputName)
    {
      WebReportDataJson? formData = WebReportDataJson.load(formDataName);
      DocHelper doc = DocHelper.create(docType);
      if (formData != null)
      {
        try
        {
          int head = 2; //order of header

          List<string> row = new List<string>();
          doc.begin();
          doc.addHeader(head, formData.LocationName);
          List<double> colWidth = new List<double>();
          // head
          DataTable tab = new DataTable();
          tab.Columns.Add(".", typeof(string));
          colWidth.Add(1500);
          tab.Columns.Add("-", typeof(string));
          colWidth.Add(3500);
          tab.Rows.Add(MyResources.ExecutedBy, formData.Author);
          tab.Rows.Add(MyResources.frmCreatePrjLocation, formData.LocationDescription);
          tab.Rows.Add(MyResources.Comment, formData.Comment);
          string str;
          if (string.IsNullOrEmpty(formData.TimeSpan))
          {
            DateTime start = new DateTime(2100, 1, 1);
            DateTime end = new DateTime(1900, 1, 1);
            foreach (SumReportItem it in rep.Days)
            {
              if (it.Date < start)
                start = it.Date;
              if (it.Date > end)
                end = it.Date;
            }
            str = start.ToString("dd.MM.yyyy") + " - " + end.ToString("dd.MM.yyyy") +
                         ", " + rep.Days.Count.ToString() + " Nächte";
          }
          else
            str = formData.TimeSpan;
          tab.Rows.Add("Zeitraum", str);
          tab.Rows.Add("Witterung", formData.Weather);
          doc.addTable(tab, colWidth, 1, 0, true);

          //
          doc.addHeader(head, MyResources.reportEvaluationOfTheResults);
          doc.addText(formData.Comment);

          //evaluation method
          doc.addHeader(head, MyResources.EvaluationMethod);
          doc.addText(formData.Method);

          // list of detected species
          doc.addHeader(head, MyResources.reportListOfDetectedSpecies);
          doc.addText(formData.Definitions);
          DataTable tbSpec = new DataTable();
          DataColumn col = new DataColumn($"{MyResources.Species}", typeof(string));
          tbSpec.Columns.Add(col);
          col = new DataColumn($"{MyResources.Calls} [%]", typeof(string));
          tbSpec.Columns.Add(col);
          tbSpec.Columns.Add($"{MyResources.Activity} [%]", typeof(string));
          tbSpec.Columns.Add(MyResources.Comment, typeof(string));
          tbSpec.Columns.Add("Mögl. Verwechslungsarten", typeof(string));
          tbSpec.Rows.Add("");
          foreach (string spec in rep.getEvidencedSpecies())
          {
            {
              SpeciesInfos info = SpeciesInfos.findAbbreviation(spec, speciesInfo);
              if (info != null)
              {
                SpeciesWebInfo? webInfo = formData.findSpecies(spec);
                if (webInfo != null)
                  tbSpec.Rows.Add(info.Local, rep.getPerCentStr(spec, 1), rep.getActivityPercentageStr(spec, 1), rep.addSocialInfo(spec, webInfo.Comment, ", "), formData.findSpecies(spec)!.Confusion);
                else
                  tbSpec.Rows.Add(info.Local, rep.getPerCentStr(spec, 1), rep.getActivityPercentageStr(spec, 1), rep.addSocialInfo(spec, "", ", "), "");
              }
            }
          }
          doc.addTable(tbSpec, colWidth);


          // list of activity diagrams
          doc.addHeader(head, MyResources.reportActivityDiagrams);
          for (int j = 0; j < rep.Activities.Count; j++)
          {
            string imgFile = $"activity_{rep.Activities[j].Species}.png";
            doc.addImage(imgFile, $"activity diagram {rep.Activities[j].Species}", 400);
          }


          // table for automatic count results
          doc.addHeader(head, MyResources.reportResultsOfAutomaticCounting);

          DataTable tbCount = createCallTable(rep);
          doc.addTable(tbCount, colWidth);

          // pictures of the recording device
          doc.addHeader(head, MyResources.reportPositioningRecorder);
          if (!string.IsNullOrEmpty(formData.ImgLandscape) && !string.IsNullOrEmpty(formData.ImgPortrait))
          {
            string img = formData.ImgLandscape.Replace(srcDir + "\\", "");
            doc.addImage(img, $"view recorder 1", 400);
            img = formData.ImgPortrait.Replace(srcDir + "\\", "");
            doc.addImage(img, $"view recorder 2", 400 * 4 / 3);
          }
          doc.end();
          doc.saveAs(outputName);
        }
        catch (Exception ex)
        {
          DebugLog.log("failed to create report: " + ex.ToString(), enLogType.ERROR);
        }
      }
      else
        DebugLog.log("could not load file '" + formDataName + "'", enLogType.ERROR);
    }

    private static DataTable createCallTable(SumReportJson rep)
    {
      DataTable tbCount = new DataTable();
      tbCount.Columns.Add("-");
      tbCount.Columns.Add("Summen");
      foreach (SumReportItem day in rep.Days)
        tbCount.Columns.Add(day.Date.ToString("dd.MM.yy"));

      for (int i = 0; i < rep.Species.Count + 5; i++)
      {
        string[] r = new string[tbCount.Columns.Count];
        for (int j = 0; j < tbCount.Columns.Count; j++)
          r[j] = " ";
        tbCount.Rows.Add(r);
      }

      // 1st column
      tbCount.Rows[0][0] = "geogr. Breite";
      tbCount.Rows[1][0] = "geogr. Länge";
      tbCount.Rows[2][0] = "Temperatur [°C]";
      tbCount.Rows[3][0] = "Luftfeuchte [%]";
      rep.Species.Sort();

      for (int i = 0; i < rep.Species.Count; i++)
        tbCount.Rows[i + 4][0] = rep.Species[i];

      // columns with data
      int c = 2;
      foreach (SumReportItem it in rep.Days)
      {
        tbCount.Rows[0][c] = it.Latitude.ToString("00.#####", CultureInfo.InvariantCulture);
        tbCount.Rows[1][c] = it.Longitude.ToString("000.#####", CultureInfo.InvariantCulture);
        tbCount.Rows[2][c] = $"{it.TempMin} ... {it.TempMax}";
        tbCount.Rows[3][c] = $"{it.HumidityMin} ... {it.HumidityMax}";
        for (int i = 0; i < rep.Species.Count; i++)
        {
          SumItem? sumIt = SumItem.find(rep.Species[i], it.SpecList);
          if (sumIt != null)
            tbCount.Rows[i + 4][c] = sumIt.Count.ToString();
          else
            tbCount.Rows[i + 4][c] = "0";
        }
        c++;
      }

      c = 1;
      // add col with sums
      for (int i = 0; i < rep.Species.Count; i++)
        tbCount.Rows[i + 4][c] = rep.getSumStr(rep.Species[i]);
      return tbCount;
    }

    private string findFile(string part, string folder, string extension)
    {
      string retVal = "";
      DirectoryInfo d = new DirectoryInfo(folder);
      FileInfo[] files = d.GetFiles("*" + extension);
      foreach (FileInfo file in files) 
      {
        if (Path.GetFileName(file.Name).ToLower().IndexOf(part.ToLower()) >= 0)
        {
          retVal = file.Name;
          break;
        }
      }
      return retVal;
    }
  }

  public class TextFile
  {
    List<string> _lines = new List<string>();
    string _name = "";

    public void read(string name)
    {
      _name = name;
      _lines = File.ReadAllLines(name).ToList<string>();
    }

    public void save()
    {
      File.WriteAllLines(_name, _lines.ToArray());
    }

    public void saveAs(string name)
    {
      File.WriteAllLines(name, _lines.ToArray());
    }

    public string getLine(int i)
    {
      string retVal = "";
      if ((i >= 0) && (i < _lines.Count))
        retVal = _lines[i];
      return retVal;
    }

    public void setLine(int i, string str)
    {
      if ((i >= 0) && (i < _lines.Count))
        _lines[i] = str;
    }

    public int findLine(string str)
    {
      int retVal = -1;
      for (int i = 0; i < _lines.Count; i++)
      {
        if (_lines[i].IndexOf(str) >= 0)
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }

    public void insert(int i, string line)
    {
      _lines.Insert(i, line);
    }

    public void removeLine(int i)
    {
      if ((i >= 0) && (i < _lines.Count))
        _lines.RemoveAt(i);
    }

    public void Replace(string oldStr, string newStr)
    {
      for (int i = 0; i < _lines.Count; i++)
      {
        _lines[i] = _lines[i].Replace(oldStr, newStr);
      }
    }
  }
}
