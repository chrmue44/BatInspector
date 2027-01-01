/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2025-11-01                                       
 *   Copyright (C) 2025: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/
using libParser;
using System.Text.RegularExpressions;
using System.Globalization;
using System.IO;
using System.Text;



/*
 * https://github.com/riggsd/guano-py
 * https://www.wildlifeacoustics.com/SCHEMA/GUANO.html
 * 
 */


namespace BatInspector
{
  enum enGuanoToken
  {
    NAME = 0,
    DIVIDER = 1,
    NUMBER = 2,
    SPECIAL = 3,
    EOL = 4,
    EOF = 5,
    JSON_STR = 6,
    UNKNOWN = 7,
  }

  enum enGuanoVarType
  {
    FLOAT,
    TIME,
    STRING,
    LOCATION,
    MIXED
  }

  public class GuanoItem
  {
    public string NameSpace { get; set; }
    public string FieldName { get; set; }
    public string Value { get; set; }
    public string Comment { get; set; }
  
    public GuanoItem()
    {
      NameSpace = "";
      FieldName = "";
      Value = "";
      Comment = "";
    }

    public GuanoItem(string nameSpace, string fieldName, string value)
    {
      NameSpace = nameSpace;
      FieldName = fieldName;
      Value = value;

      Comment = "";
    }

    public override string ToString()
    {
      if(string.IsNullOrEmpty(NameSpace))       
        return $"{FieldName}:{Value}\n";
      else
        return $"{NameSpace}|{FieldName}:{Value}\n";
    }
  }


  class GuanoDictItem
  {
    public string Name { get; set; }
    public enGuanoVarType Type {get; set; }

    public GuanoDictItem(string name, enGuanoVarType type)
    {
      Name = name;
      Type = type;
    }
  }


  public class Guano
  {
    byte[] _buf = new byte[0];
    string _name = "";
    int _pos = 0;
    byte[] _data;

    List<GuanoItem> _items = new List<GuanoItem>();


    public string ChunkId { get; private set; }
    public UInt32 ChunkSize { get; private set; }

    public List<GuanoItem> Fields { get { return _items; } }

    const string GUANO_SPEC_CHAR = "-+(),.{}[]";
    const string GUANO_NAME_CHAR = "|./_\\#=";

    static GuanoDictItem[] _dictionary = new GuanoDictItem[]
    {
      new GuanoDictItem("GUANO|Version", enGuanoVarType.FLOAT),
      new GuanoDictItem("Filter HP",enGuanoVarType.FLOAT),
      new GuanoDictItem("Filter LP",enGuanoVarType.FLOAT),
      new GuanoDictItem("Firmware Version", enGuanoVarType.STRING),
      new GuanoDictItem("Hardware Version", enGuanoVarType.STRING),
      new GuanoDictItem("Humidity",enGuanoVarType.FLOAT),
      new GuanoDictItem("Length",enGuanoVarType.FLOAT),
      new GuanoDictItem("Loc Position",enGuanoVarType.LOCATION),
      new GuanoDictItem("OAD|Loc Source", enGuanoVarType.STRING),
      new GuanoDictItem("OAD|Recording Settings", enGuanoVarType.MIXED),
      new GuanoDictItem("Loc Accuracy",enGuanoVarType.FLOAT),
      new GuanoDictItem("Loc Elevation",enGuanoVarType.FLOAT),
      new GuanoDictItem("Make", enGuanoVarType.STRING),
      new GuanoDictItem("Model",enGuanoVarType.STRING),
      new GuanoDictItem("Original Filename", enGuanoVarType.STRING),
      new GuanoDictItem("Samplerate",enGuanoVarType.FLOAT),
      new GuanoDictItem("BatSpy|GAIN", enGuanoVarType.STRING),
      new GuanoDictItem("BatSpy|Trigger AMP",enGuanoVarType.FLOAT),
      new GuanoDictItem("BatSpy|Trigger TYPE", enGuanoVarType.STRING),
      new GuanoDictItem("BatSpy|Trigger EVENTLEN",enGuanoVarType.FLOAT),
      new GuanoDictItem("BatSpy|Trigger FREQ",enGuanoVarType.FLOAT),
      new GuanoDictItem("BatSpy|Trigger FILTTYPE",enGuanoVarType.STRING),
      new GuanoDictItem("BatSpy|AMP",enGuanoVarType.STRING),
      new GuanoDictItem("Serial",enGuanoVarType.STRING),
      new GuanoDictItem("TE",enGuanoVarType.FLOAT),
      new GuanoDictItem("Temperature Ext",enGuanoVarType.FLOAT),
      new GuanoDictItem("Temperature Int",enGuanoVarType.FLOAT),
      new GuanoDictItem("Timestamp",enGuanoVarType.TIME),
    };

    public Guano()
    {
      ChunkId = "guan";
      ChunkSize = 8;
      _data = new byte[8];
    }

    public Guano(byte[] data)
    {
      ChunkId = System.Text.Encoding.ASCII.GetString(data, 0, 4);
      ChunkSize = BitConverter.ToUInt32(data, 4);
      #if DEBUG
      string guanoStr = System.Text.Encoding.ASCII.GetString(data, 8, data.Length - 8);
      #endif
      _data = WavFile.partArray(data, 8, data.Length - 8);
      parse(_data);
    }

    public byte[] GetBytes()
    {
      ChunkSize = (UInt32)_data.Length;
      List<byte> bytes = new List<byte>();
      bytes.AddRange(Encoding.ASCII.GetBytes(ChunkId));
      bytes.AddRange(BitConverter.GetBytes(ChunkSize));
      foreach (byte b in _data)
        bytes.Add(b);
      return bytes.ToArray();
    }

    public UInt32 Length()
    {
      return (UInt32)_data.Length + 8;
    }

    public GuanoItem? getField(string fieldName, string nameSpace = "")
    {
      GuanoItem? retVal = null;
      foreach(GuanoItem field in _items)
      {
        if ((field.NameSpace == nameSpace) && (field.FieldName == fieldName))
        {
          retVal = field;
          break;
        }
      }
      return retVal;
    }

    public int getFieldIndex(string fieldName, string nameSpace = "")
    {
      int retVal = -1;
      for(int i = 0; i < _items.Count; i++)
      {
        if ((_items[i].NameSpace == nameSpace) && (_items[i].FieldName == fieldName))
        {
          retVal = i;
          break;
        }
      }
      return retVal;
    }

    public void setField(GuanoItem item)
    {
      int idx = getFieldIndex(item.FieldName, item.NameSpace);
      if (idx >= 0)
        _items[idx] = item;
    }

    public BatRecord getMetaData()
    {
      BatRecord retVal = new BatRecord();
      retVal.Samplerate = getFieldAsString("Samplerate");
      retVal.Temparature =  getFieldAsString("Temperature Ext");
      retVal.Humidity = getFieldAsString("Humidity");
      retVal.GPS.Position = getFieldAsString("Loc Position");
      retVal.DateTime = toLocalTimeString(getFieldAsString("Timestamp"));
      return retVal;
    }


    /// <summary>
    /// convert a Guano time stamp to the format used in the info files (local time, without time zone and decimals)
    /// </summary>
    /// <returns>empty string if the time stamp is missing or invalid</returns>
    private static string toLocalTimeString(string timestamp)
    {
      Match m = Regex.Match(timestamp, @"^(\d{4}-\d\d-\d\d)[T ]?(\d\d:\d\d:\d\d)(\.\d+)?\s*(.*)$");
      if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value + "T" + m.Groups[2].Value, ElekonInfoFile.DATE_FORMAT,
                                                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t))
      {
        if (timestamp != "")
          DebugLog.log($"unknown format of Guano time stamp: '{timestamp}'", enLogType.ERROR);
        return "";
      }
      // with an offset (e.g. +02:00) the time is already the local time at the recording site
      if (m.Groups[4].Value == "Z")
        t = DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime();
      return t.ToString(ElekonInfoFile.DATE_FORMAT, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// read the start time of a recording without reading the audio data
    /// </summary>
    /// <param name="wavName">full name of the wav file</param>
    /// <returns>time in UTC, null if there is no time stamp or its time zone is unknown</returns>
    public static DateTime? readUtcTime(string wavName)
    {
      Match m = Regex.Match(readText(wavName), @"^Timestamp\s*:\s*(\d{4}-\d\d-\d\d)[T ]?(\d\d:\d\d:\d\d(\.\d{1,7})?)\s*(Z|[+-]\d\d:?\d\d)\s*$", RegexOptions.Multiline);
      if (m.Success && DateTimeOffset.TryParse($"{m.Groups[1].Value}T{m.Groups[2].Value}{m.Groups[4].Value}",
                                               CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset time))
        return time.UtcDateTime;
      return null;
    }

    /// <summary>
    /// read the time expansion factor of a recording without reading the audio data
    /// </summary>
    /// <param name="wavName">full name of the wav file</param>
    /// <returns>1 if the recording is not time-expanded or the factor is unknown</returns>
    public static double readTimeExpansion(string wavName)
    {
      Match m = Regex.Match(readText(wavName), @"^TE\s*:\s*(\d+(\.\d+)?)\s*$", RegexOptions.Multiline);
      double factor = m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
      return factor > 0 ? factor : 1;
    }

    /// <summary>
    /// read the Guano data of a file without reading the audio data
    /// </summary>
    /// <returns>empty string if there are no Guano data</returns>
    private static string readText(string wavName)
    {
      try
      {
        using (BinaryReader reader = new BinaryReader(File.OpenRead(wavName)))
        {
          Stream stream = reader.BaseStream;
          stream.Position = 12;
          while (stream.Position <= stream.Length - 8)
          {
            string id = Encoding.ASCII.GetString(reader.ReadBytes(4));
            long end = reader.ReadUInt32() + stream.Position;
            if (end > stream.Length)
              break;
            if (id == "guan")
              return Encoding.UTF8.GetString(reader.ReadBytes((int)(end - stream.Position)));
            stream.Position = end;
          }
        }
      }
      catch (Exception ex)
      {
        DebugLog.log($"could not read Guano data of {wavName}: {ex.Message}", enLogType.ERROR);
      }
      return "";
    }

    /// <summary>
    /// replace the position in the Guano data of a wav file. Audio data and all other chunks remain unchanged.
    /// Files without Guano data or without position are not modified.
    /// </summary>
    /// <param name="wavName">full name of the wav file</param>
    /// <param name="position">position, e.g. "49.123 8.123"</param>
    public static void replacePosition(string wavName, string position)
    {
      byte[] file = File.ReadAllBytes(wavName);
      int pos = 12;
      while (pos <= file.Length - 8)
      {
        string id = Encoding.ASCII.GetString(file, pos, 4);
        long end = (long)pos + 8 + BitConverter.ToUInt32(file, pos + 4);
        if (end > file.Length)
          break;
        if (id == "guan")
        {
          string text = Encoding.UTF8.GetString(file, pos + 8, (int)end - pos - 8);
          string newText = Regex.Replace(text, @"^Loc Position\s*:[^\r\n]*", "Loc Position:" + position, RegexOptions.Multiline);
          if (newText != text)
          {
            byte[] data = Encoding.UTF8.GetBytes(newText);
            List<byte> bytes = new List<byte>(file.Take(pos + 4));
            bytes.AddRange(BitConverter.GetBytes((UInt32)data.Length));
            bytes.AddRange(data);
            bytes.AddRange(file.Skip((int)end));
            byte[] newFile = bytes.ToArray();
            BitConverter.GetBytes((UInt32)(newFile.Length - 8)).CopyTo(newFile, 4);
            File.WriteAllBytes(wavName, newFile);
          }
          break;
        }
        pos = (int)end;
      }
    }

    private double getFieldAsDouble(string fieldName, string nameSpace = "")
    {
      double retVal = 0;
      bool ok = false;
      GuanoItem? it = getField(fieldName, nameSpace);
      if(it != null)
        ok = double.TryParse(it.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out retVal);
      if (!ok)
        DebugLog.log($"could not read Guano field {fieldName} as double", enLogType.ERROR);
      return retVal;
    }

    private string getFieldAsString(string fieldName, string nameSpace = "", bool logError = false)
    {
      string retVal = "";
      GuanoItem? it = getField(fieldName, nameSpace);
      if (it != null)
        retVal = it.Value;
      else if(logError)
        DebugLog.log($"could not read Guano field {fieldName}", enLogType.ERROR);
      return retVal;
    }

    public void writeDataToChunk()
    {
      List<byte> data = new List<byte>();
      foreach(GuanoItem it in _items)
      {
        string str = it.ToString();
        foreach(char c in str)
        {
          data.Add((byte)c);
        }
      }
      _data = data.ToArray();
    }

    private void parse(byte[] s)
    {
      GuanoItem par;
      _buf = s;
      _pos = 0;
      enGuanoToken tok;
      string str = System.Text.Encoding.UTF8.GetString(s,0, s.Length);
      _items.Clear();
      do
      {
        par = new GuanoItem();
        tok = getToken();
        if (tok == enGuanoToken.NAME)
        {
          par.FieldName = "";
          do
          {
            if (par.FieldName != "")
              par.FieldName += " ";
            par.FieldName += _name;
            tok = getToken();
          } while (tok == enGuanoToken.NAME);
          GuanoDictItem? dictEntry = getDictEntry(par.FieldName);

          bool pushBack = false;
          if (dictEntry != null )
          {
            par.Comment = "";
            if (tok == enGuanoToken.DIVIDER)
            {
              tok = getToken();
              switch(dictEntry.Type)
              {

                case enGuanoVarType.FLOAT:
                  if (tok == enGuanoToken.NUMBER)
                  {
                    par.Value = _name;
                    pushBack = true;
                  }
                  break;

                case enGuanoVarType.LOCATION:
                  par.Value = _name;
                  tok = getToken();
                  par.Value += " " + _name;
                  pushBack = true;
                  break;

                case enGuanoVarType.TIME:
                  if (tok == enGuanoToken.NUMBER)
                  {
                    par.Value = _name;
                    tok = getToken();
                    while (tok != enGuanoToken.EOL)
                    {
                      par.Value += _name;
                      tok = getToken();
                    }
                    pushBack = true;
                  }
                  break;

                case enGuanoVarType.MIXED:
                  if ((tok == enGuanoToken.NAME) || (tok == enGuanoToken.NUMBER))
                  {
                    tok = handleExtendedGuanoString(par);
                    pushBack = true;
                  }
                  break;

                case enGuanoVarType.STRING:
                default:
                  if ((tok == enGuanoToken.NAME) || (tok == enGuanoToken.JSON_STR))
                  {
                    tok = handleExtendedGuanoString(par);
                    pushBack = true;
                  }
                  break;
              }
            }
          }
          else
          {
            tok = getToken();
            par.Comment = "unknown FieldName";
            while ((tok != enGuanoToken.EOL) && (tok != enGuanoToken.EOF))
            {
              par.Value += _name;
              tok = getToken();
            }
            pushBack = true;
          }

          if (pushBack)
          {
            string[] toks = par.FieldName.Split('|');
            if (toks.Length > 1)
            {
              par.NameSpace = toks[0];
              par.FieldName = toks[1];
              for(int i = 2; i < toks.Length; i++)
                par.FieldName += $"|{toks[i]}";

            }
            else
              par.NameSpace = "";
            _items.Add(par);
          }
          while ((tok != enGuanoToken.EOL) && (tok != enGuanoToken.EOF))
            tok = getToken();
        }
      }
      while (tok != enGuanoToken.EOF);
    }

    private enGuanoToken handleExtendedGuanoString(GuanoItem par)
    {
      enGuanoToken tok;
      par.Value = _name;
      tok = getToken();
      while (tok != enGuanoToken.EOL)
      {
        if ((tok == enGuanoToken.NAME) || (tok == enGuanoToken.JSON_STR) || (tok == enGuanoToken.NUMBER))
          par.Value += " ";
        par.Value += _name;
        tok = getToken();
      }

      return tok;
    }

    public void copyMetaData(WavFile wav)
    {
      if(wav.Guano == null)
        return;
      _data = new byte[wav.Guano._data.Length];
      Array.Copy(wav.Guano._data, _data, wav.Guano._data.Length);
      ChunkId = wav.Guano.ChunkId;
      ChunkSize = wav.Guano.ChunkSize;
    }

    /// <summary>
    /// adapt time stamp and length if the file is a part of a longer recording.
    /// All other fields (also unknown ones) remain unchanged.
    /// </summary>
    /// <param name="offset">start of the part within the recording [s]</param>
    /// <param name="duration">length of the part [s]</param>
    public void adjustToPart(double offset, double duration)
    {
      string[] lines = Encoding.UTF8.GetString(_data).Split('\n');
      for (int i = 0; i < lines.Length; i++)
      {
        int pos = lines[i].IndexOf(':');
        if (pos < 0)
          continue;
        string name = lines[i].Substring(0, pos).Trim();
        string value = lines[i].Substring(pos + 1).Trim();
        if (name == "Timestamp")
          lines[i] = "Timestamp:" + shiftTimestamp(value, offset);
        else if (name == "Length")
          lines[i] = "Length:" + duration.ToString("0.###", CultureInfo.InvariantCulture);
      }
      _data = Encoding.UTF8.GetBytes(string.Join("\n", lines));
      ChunkSize = (UInt32)_data.Length;
      parse(_data);
    }

    /// <summary>
    /// add an offset to a time stamp. The number of decimals and the time zone (if present) are preserved
    /// </summary>
    private static string shiftTimestamp(string timestamp, double offset)
    {
      Match m = Regex.Match(timestamp, @"^(\d{4}-\d\d-\d\d)([T ])(\d\d:\d\d:\d\d)(\.\d{1,7})?(.*)$");
      if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value + "T" + m.Groups[3].Value, "yyyy-MM-ddTHH:mm:ss",
                                                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t))
      {
        DebugLog.log($"unknown format of Guano time stamp: '{timestamp}'", enLogType.ERROR);
        return timestamp;
      }
      string fraction = m.Groups[4].Value;
      if (fraction != "")
        t = t.AddSeconds(double.Parse("0" + fraction, CultureInfo.InvariantCulture));
      t = t.AddSeconds(offset);
      string retVal = t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + m.Groups[2].Value +
                      t.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
      if (fraction != "")
        retVal += t.ToString("." + new string('f', fraction.Length - 1), CultureInfo.InvariantCulture);
      return retVal + m.Groups[5].Value;
    }

    public void createMetaData(BatRecord rec, int timeExpFactor = 1)
    {
      GuanoItem item = getItem("GUANO", "Version");
      item.Value = "1.0";
      item = getItem("", "Timestamp");
      item.Value = rec.DateTime;
      item = getItem("", "Firmware Version");
      item.Value = rec.Firmware;
      item = getItem("", "Serial");
      item.Value = rec.SN;
      item = getItem("", "Length");
      item.Value = rec.Duration;
      item = getItem("", "TE");
      item.Value = $"{timeExpFactor}";
      item = getItem("", "Loc Position");
      item.Value = rec.GPS.Position;
      item = getItem("", "Samplerate");
      item.Value = rec.Samplerate;
      if (!string.IsNullOrEmpty(rec.Temparature))
      {
        item = getItem("", "Temperature Ext");
        item.Value = rec.Temparature;
      }
      if (!string.IsNullOrEmpty(rec.Humidity))
      {
        item = getItem("", "Humidity");
        item.Value = rec.Humidity;
      }
      if (!string.IsNullOrEmpty(rec.Trigger.TriggerType))
      {
        item = getItem("BatSpy", "Trigger TYPE");
        item.Value = rec.Trigger.TriggerType;
      }
      if (!string.IsNullOrEmpty(rec.Trigger.Frequency))
      {
        item = getItem("BatSpy", "Trigger FREQ");
        item.Value = rec.Trigger.Frequency;
      }
      if (!string.IsNullOrEmpty(rec.Trigger.EventLength))
      {
        item = getItem("BatSpy", "Trigger EVENTLEN");
        item.Value = rec.Trigger.EventLength;
      }
      if (!string.IsNullOrEmpty(rec.Trigger.Level))
      {
        item = getItem("BatSpy", "Trigger AMP");
        item.Value = rec.Trigger.Level;
      }
      writeDataToChunk();
    }


    private GuanoItem getItem(string nameSpace, string fieldName)
    {
      foreach (GuanoItem item in _items)
      {
        if((item.NameSpace == nameSpace) && (item.FieldName == fieldName))
          return item;
      }
      GuanoItem retVal = new GuanoItem(nameSpace, fieldName, "");
      _items.Add(retVal);
      return retVal;
    }

    char getChar()
    {
      char retVal = '\0';
      if (_pos < _buf.Length)
      {
        if (((_buf[_pos] > 0) && (_buf[_pos] < 4)) || ((_buf[_pos] > 4) && (_buf[_pos] < 9)))
          retVal = '_';
        else
          retVal = (char)_buf[_pos];
        _pos++;
      }
      return retVal;
    }

    void putBack()
    {
      if (_pos > 0)
        _pos--;
    }

    GuanoDictItem? getDictEntry(string key)
    {
      foreach (GuanoDictItem d in _dictionary)
      {
        if (d.Name == key)
          return d;
      }
      return null;
    }

    enGuanoToken getToken()
    {
      enGuanoToken retVal = enGuanoToken.EOF;
      char c;
      do
      {
        c = getChar();
      } while (Utils.isWhiteSpace(c));
      switch (c)
      {
        case '\0':
          retVal = enGuanoToken.EOF;
          break;
        case ':':
          retVal = enGuanoToken.DIVIDER;
          _name = ":";
          break;
        case '[':
          {
            int braceCnt = 1;

            _name = "" + c;
            while ((c != ']') && (braceCnt != 0))
            {
              c = getChar();
              if (c == '[')
                braceCnt++;
              if(c == ']')
                braceCnt--;
              _name += c;
            }
            retVal = enGuanoToken.JSON_STR;
          }
          break;
          
        case '{':
          {
            int braceCnt = 1;

            _name = "" + c;
            while ((c != '}') && (braceCnt != 0))
            {
              c = getChar();
              if (c == '{')
                braceCnt++;
              if (c == '}')
                braceCnt--;
              _name += c;
            }
            retVal = enGuanoToken.JSON_STR;
          }
          break; 

        case '\n':
          retVal = enGuanoToken.EOL;
          break;

        default:
          _name = "";
          if (Utils.isdigit(c) || (c == '-'))
          {
            _name += c;
            c = getChar();
            while (Utils.isdigit(c) || (c == '.'))
            {
              _name += c;
              c = getChar();
            }
            if(c != 0)
              putBack();
            retVal = enGuanoToken.NUMBER;
          }
          else if(GUANO_SPEC_CHAR.IndexOf(c) >= 0)
          {
            _name += c;
            retVal = enGuanoToken.SPECIAL;
          }
          else
          {
            int cnt = 0;
            while (Utils.isalpha(c) || (GUANO_NAME_CHAR.IndexOf(c) >= 0)  || (( c & 0x80) > 0))
            {
              _name += c;
              cnt++;
              c = getChar();
            }
            if ((c != 0) && (cnt > 0))
            {
              putBack();
              retVal = enGuanoToken.NAME;
            }
            else
            {
              _name = "";
              _name += c;
              retVal = enGuanoToken.UNKNOWN;
            }
          }
          break;
      }
      return retVal;
    }
  }
}
