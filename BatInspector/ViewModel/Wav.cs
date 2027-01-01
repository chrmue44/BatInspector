/********************************************************************************
 *               Author: Christian Müller
 *     Date of creation: 2021-08-10                                       
 *   Copyright (C) 2023: Christian Müller chrmue44(at)gmail(dot).com
 *
 *              Licence:  CC BY-NC 4.0 
 ********************************************************************************/
using System.IO;
using System.Text;
using libParser;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NAudio.Flac;

namespace BatInspector
{
  //https://www.codeguru.com/dotnet/making-sounds-with-waves-using-c/
  //https://isip.piconepress.com/projects/speech/software/tutorials/production/fundamentals/v1.0/section_02/s02_01_p05.html

  public class RawImportParams
  {
    public uint SampleRate { get; set; }
    public ushort Channels { get; set; } = 1;
    public ushort BitsPerSample { get; set; } = 16;

  }

  public class WaveHeader
  {
    private const string FILE_TYPE_ID = "RIFF";
    private const string MEDIA_TYPE_ID = "WAVE";

    public string FileTypeId { get; private set; }
    public UInt32 FileLength { get; set; }
    public string MediaTypeId { get; private set; }
    public WaveHeader()
    {
      FileTypeId = FILE_TYPE_ID;
      MediaTypeId = MEDIA_TYPE_ID;
      // Minimum size is always 4 bytes
      FileLength = 4;
    }

    public WaveHeader(byte[] data)
    {
      FileTypeId = System.Text.Encoding.ASCII.GetString(data, 0, 4);
      MediaTypeId = System.Text.Encoding.ASCII.GetString(data, 8, 4);
      // Minimum size is always 4 bytes
      FileLength = BitConverter.ToUInt32(data, 4);
    }

    public byte[] GetBytes()
    {
      List<Byte> chunkData = new List<byte>();
      chunkData.AddRange(Encoding.ASCII.GetBytes(FileTypeId));
      chunkData.AddRange(BitConverter.GetBytes(FileLength));
      chunkData.AddRange(Encoding.ASCII.GetBytes(MediaTypeId));
      return chunkData.ToArray();
    }
  }

  public class FormatChunk
  {
    private ushort _bitsPerSample;
    private ushort _channels;
    private uint _frequency;
    private const string CHUNK_ID = "fmt ";

    public string ChunkId { get; private set; }
    public UInt32 ChunkSize { get; private set; }
    public UInt16 FormatTag { get; private set; }

    public UInt16 Channels
    {
      get { return _channels; }
      set { _channels = value; RecalcBlockSizes(); }
    }

    public UInt32 Frequency
    {
      get { return _frequency; }
      set { _frequency = value; RecalcBlockSizes(); }
    }

    public UInt32 AverageBytesPerSec { get; private set; }

    public UInt16 BlockAlign { get; private set; }

    public UInt16 BitsPerSample
    {
      get { return _bitsPerSample; }
      set { _bitsPerSample = value; RecalcBlockSizes(); }
    }

    public FormatChunk(byte[] data)
    {
      ChunkId = System.Text.Encoding.ASCII.GetString(data, 0, 4);
      ChunkSize = BitConverter.ToUInt32(data, 4);
      FormatTag = BitConverter.ToUInt16(data, 8);
      Channels = BitConverter.ToUInt16(data, 10);
      Frequency = BitConverter.ToUInt32(data, 12);
      AverageBytesPerSec = BitConverter.ToUInt32(data, 16);
      BlockAlign = BitConverter.ToUInt16(data, 20);
      BitsPerSample = BitConverter.ToUInt16(data, 22);
    }

    public FormatChunk(ushort chans, uint freq)
    {
      ChunkId = CHUNK_ID;
      ChunkSize = 16;
      FormatTag = 1;       // MS PCM (Uncompressed wave file)
      Channels = chans;        // Default to stereo
      Frequency = freq;   // Default to 44100hz
      BitsPerSample = 16;  // Default to 16bits
      RecalcBlockSizes();
    }

    public FormatChunk()
    {
      ChunkId = CHUNK_ID;
      ChunkSize = 16;
      FormatTag = 1;       // MS PCM (Uncompressed wave file)
      Channels = 1;        // Default to stereo
      Frequency = 41000;   // Default to 44100hz
      BitsPerSample = 16;  // Default to 16bits
      RecalcBlockSizes();
    }

    private void RecalcBlockSizes()
    {
      BlockAlign = (UInt16)(_channels * (_bitsPerSample / 8));
      AverageBytesPerSec = _frequency * BlockAlign;
    }

    public byte[] GetBytes()
    {
      List<Byte> chunkBytes = new List<byte>();

      chunkBytes.AddRange(Encoding.ASCII.GetBytes(ChunkId));
      chunkBytes.AddRange(BitConverter.GetBytes(ChunkSize));
      chunkBytes.AddRange(BitConverter.GetBytes(FormatTag));
      chunkBytes.AddRange(BitConverter.GetBytes(Channels));
      chunkBytes.AddRange(BitConverter.GetBytes(Frequency));
      chunkBytes.AddRange(BitConverter.GetBytes(AverageBytesPerSec));
      chunkBytes.AddRange(BitConverter.GetBytes(BlockAlign));
      chunkBytes.AddRange(BitConverter.GetBytes(BitsPerSample));

      return chunkBytes.ToArray();
    }

    public UInt32 Length()
    {
      return (UInt32)GetBytes().Length;
    }

  }

  public class DataChunk
  {
    private const string CHUNK_ID = "data";

    public string ChunkId { get; private set; }
    public UInt32 ChunkSize { get; set; }
    public short[] WaveData { get; private set; }

    public DataChunk()
    {
      ChunkId = CHUNK_ID;
      ChunkSize = 0;  // Until we add some data
      WaveData = new short[0];
    }

    public DataChunk(byte[] data)
    {
      ChunkId = System.Text.Encoding.ASCII.GetString(data, 0, 4);
      ChunkSize = BitConverter.ToUInt32(data, 4);
      WaveData = new short[0];
    }

    public UInt32 Length()
    {
      return (UInt32)GetBytes().Length;
    }

    public byte[] GetBytes()
    {
      List<Byte> chunkBytes = new List<Byte>();

      chunkBytes.AddRange(Encoding.ASCII.GetBytes(ChunkId));
      chunkBytes.AddRange(BitConverter.GetBytes(ChunkSize));
      byte[] bufferBytes = new byte[WaveData.Length * 2];
      Buffer.BlockCopy(WaveData, 0, bufferBytes, 0,
         bufferBytes.Length);
      chunkBytes.AddRange(bufferBytes.ToList());

      return chunkBytes.ToArray();
    }


    public void AddSampleData(byte[] data, int offs, int len, int bitsPerSample, int chanCount)
    {
      int size = len / bitsPerSample * 8 / chanCount;
      WaveData = new short[size];
      if (chanCount == 1)
      {
        if (bitsPerSample == 16)
        {
          for (int i = 0; i < size; i++)
          {
            int s = (data[offs] << 16) | (data[offs + 1] << 24);
            WaveData[i] = (short)(s >> 16);
            offs += 2;
          }
          ChunkSize = (UInt32)(WaveData.Length * 2);
        }
        else if (bitsPerSample == 24)
        {
          for (int i = 0; i < size; i++)
          {
            int s = (data[offs] << 8) | (data[offs + 1] << 16) | (data[offs + 2] << 24);
            WaveData[i] = (short)(s >> 16);
            offs += 3;
          }
          ChunkSize = (UInt32)(WaveData.Length * 3);
        }
        else if (bitsPerSample == 32)
        {
          for (int i = 0; i < size; i++)
          {
            int s = data[offs] | (data[offs + 1] << 8) | (data[offs + 2] << 16) | (data[offs + 3] << 24);
            WaveData[i] = (short)(s >> 16);
            offs += 4;
          }
          ChunkSize = (UInt32)(WaveData.Length * 4);
        }
      }
      else
      {
        if (bitsPerSample == 16)
        {
          for (int i = 0; i < size; i++)
          {
            int sl = (data[offs] << 16) | (data[offs + 1] << 24);
            int sr = (data[offs + 2] << 16) | (data[offs + 3] << 24);
            WaveData[i] = (short)((sl + sr) >> 17);
            offs += 4;
          }
          ChunkSize = (UInt32)(WaveData.Length * 2);
        }
        else if (bitsPerSample == 24)
        {
          for (int i = 0; i < size; i++)
          {
            int sl = (data[offs] << 8) | (data[offs + 1] << 16) | (data[offs + 2] << 24);
            int sr = (data[offs + 3] << 8) | (data[offs + 4] << 16) | (data[offs + 5] << 24);
            WaveData[i] = (short)((sl + sr) >> 17);
            offs += 6;
          }
          ChunkSize = (UInt32)(WaveData.Length * 3);
        }
        else if (bitsPerSample == 32)
        {
          for (int i = 0; i < size; i++)
          {
            long sl = data[offs] | (data[offs + 1] << 8) | (data[offs + 2] << 16) | (data[offs + 3] << 24);
            long sr = data[offs + 4] | (data[offs + 5] << 8) | (data[offs + 6] << 16) | (data[offs + 7] << 24);
            WaveData[i] = (short)((sl + sr) >> 17);
            offs += 8;
          }
          ChunkSize = (UInt32)(WaveData.Length * 4);
        }
      }

    }

    public void AddSampleData(double[] leftBuffer, int idxStart, int idxEnd)
    {
      WaveData = new short[idxEnd - idxStart + 2];
      if (idxEnd >= leftBuffer.Length)
        idxEnd = leftBuffer.Length - 1;

      int bufferOffset = 0;
      for (int index = idxStart; index < idxEnd; index++)
      {
        // limit the value, otherwise a loud positive signal would become negative
        WaveData[bufferOffset] = (short)Math.Clamp(leftBuffer[index] * 32767.0, short.MinValue, short.MaxValue);
        bufferOffset++;
      }
      ChunkSize = (UInt32)WaveData.Length * 2;
    }

    public void AddSampleData(float[] leftBuffer, int idxStart, int idxEnd)
    {
      WaveData = new short[idxEnd - idxStart + 2];
      if (idxEnd >= leftBuffer.Length)
        idxEnd = leftBuffer.Length - 1;

      int bufferOffset = 0;
      for (int index = idxStart; index < idxEnd; index++)
      {
        // limit the value, otherwise a loud positive signal would become negative
        WaveData[bufferOffset] = (short)Math.Clamp(leftBuffer[index] * 32767.0, short.MinValue, short.MaxValue);
        bufferOffset++;
      }
      ChunkSize = (UInt32)WaveData.Length * 2;
    }

    /// <param name="leftBuffer">samples</param>
    /// <param name="idxStart">index of the first sample</param>
    /// <param name="idxEnd">index of the last sample (included)</param>
    public void AddSampleData(short[] leftBuffer, int idxStart, int idxEnd)
    {
      if (idxEnd >= leftBuffer.Length)
        idxEnd = leftBuffer.Length - 1;

      int size = Math.Max(0, idxEnd - idxStart + 1);
      WaveData = new short[size];
      Array.Copy(leftBuffer, idxStart, WaveData, 0, size);
      ChunkSize = (UInt32)WaveData.Length * 2;
    }
  }

  public class WavFile
  {
    private byte[] _rawData;
    WaveHeader _header;
    FormatChunk _format;
    DataChunk _data;
    string _fName;
    bool _isInitialized;
    WaveOut? _outputDevice = null;
    MemoryStream? _memStream = null;
    RawSourceWaveStream? _rawStream = null;
    Pcm16BitToSampleProvider? _sampleProvider = null;
    PlaybackState _playbackState = PlaybackState.Stopped;
    Guano? _guano = null;

    public string FileName { get { return _fName; } }

    public WaveHeader WavHeader { get { return _header; } }

    public FormatChunk FormatChunk { get { return _format; } }

    public short[] AudioSamples { get { return _data.WaveData; } }

    public Guano? Guano { get { return _guano; } }

    public PlaybackState PlaybackState
    {
      get
      {
        if (_outputDevice == null)
          return PlaybackState.Stopped;
        else
          return _outputDevice.PlaybackState;
      }
    }


    public double PlayPosition
    {
      get { return (_rawStream != null) ? (double)_rawStream.Position / _rawStream.Length * _data.WaveData.Length / _format.Frequency : 0.0; }
    }


    public WavFile()
    {
      _isInitialized = false;
      _fName = "";
      _rawData = new byte[0];
      _format = new FormatChunk();
      _data = new DataChunk();
      _header = new WaveHeader();
      _guano = null;
    }

    public static byte[] partArray(byte[] list, int startIdx, int len)
    {
      byte[] retVal = new byte[len];
      for (int i = 0; i < len; i++)
        retVal[i] = list[startIdx + i];
      return retVal;
    }

    public int readFile(string name)
    {
      int retVal = 0;
      try
      {
        _guano = null;
        _rawData = File.ReadAllBytes(name);
        byte[] hdr = partArray(_rawData, 0, 12);
        _header = new WaveHeader(hdr);
        int remainingBytes = (int)_header.FileLength - 12;

        int pos = 12;
        while (pos < _rawData.Length - 12)
        {
          if ((_rawData[pos] == 'f') && (_rawData[pos + 1] == 'm') && (_rawData[pos + 2] == 't') && (_rawData[pos + 3] == ' '))
          {
            byte[] format = partArray(_rawData, pos, 24);
            _format = new FormatChunk(format);
            int size = (int)_format.ChunkSize + _format.ChunkId.Length + sizeof(uint);
            pos += (int)size;
            remainingBytes -= size;

          }
          else if ((_rawData[pos] == 'd') && (_rawData[pos + 1] == 'a') && (_rawData[pos + 2] == 't') && (_rawData[pos + 3] == 'a'))
          {

            byte[] data = partArray(_rawData, pos, 8);
            _data = new DataChunk(data);
            pos += 4;
            int dataSize = _rawData[pos] + _rawData[pos + 1] * 256 + _rawData[pos + 2] * 65536 + _rawData[pos + 3] * 16777216;
            pos += 4;
            remainingBytes -= 8;
            if (dataSize + pos > _rawData.Length)
              dataSize = _rawData.Length - pos;
            //        _data.AddSampleData(_rawData, pos, _rawData.Length - pos, _format.BitsPerSample, _format.Channels);
            _data.AddSampleData(_rawData, pos, dataSize, _format.BitsPerSample, _format.Channels);
            pos += dataSize;
            remainingBytes -= dataSize;
          }
          else if ((_rawData[pos] == 'g') && (_rawData[pos + 1] == 'u') && (_rawData[pos + 2] == 'a') && (_rawData[pos + 3] == 'n'))
          {
            pos += 4;
            int dataSize = _rawData[pos] + _rawData[pos + 1] * 256 + _rawData[pos + 2] * 65536 + _rawData[pos + 3] * 16777216;
            pos += 4;
            byte[] guanoData = partArray(_rawData, pos - 8, dataSize + 8);
            _guano = new Guano(guanoData);
            pos += dataSize;
          }
          else
          {
            pos += 4;
            int chunkSize = _rawData[pos] + _rawData[pos + 1] * 256 + _rawData[pos + 2] * 65536 + _rawData[pos + 3] * 16777216;
            if (chunkSize <= 0)
            {
              DebugLog.log($"format error in WAV file: {name}, {remainingBytes} unrecognized remaining bytes", enLogType.WARNING);
              break;
            }
            else if (remainingBytes < chunkSize)
            {
              DebugLog.log($"format error (chunksize mismatch) in WAV file: {name}", enLogType.WARNING);
              break;
            }
            pos += 4 + chunkSize;
          }
          if (remainingBytes < 0)
            DebugLog.log($"format error (chunk too long, {-remainingBytes} Bytes) in WAV file: {name}", enLogType.DEBUG);
        }
        _fName = name;
        _isInitialized = true;
      }
      catch (Exception ex)
      {
        retVal = 1;
        DebugLog.log($"unable to read WAV file: {name}: {ex.ToString()}", enLogType.ERROR);
      }
      return retVal;
    }


    public int saveFileAs(string name)
    {
      _fName = name;
      return saveFile();
    }

    public int saveFile()
    {
      int retVal = 0;
      try
      {
        if (_isInitialized)
        {
          if (File.Exists(_fName))
            File.Delete(_fName);
          _format.BitsPerSample = 16;
          using (FileStream f = File.OpenWrite(_fName))
          {
            List<Byte> tempBytes = new List<byte>();
            _header.FileLength = 4 + _format.Length() + _data.Length();
            if (_guano != null)
              _header.FileLength += _guano.Length();
            tempBytes.AddRange(_header.GetBytes());
            tempBytes.AddRange(_format.GetBytes());
            if (_format.ChunkSize > 16)
            {
              byte[] dummy = new byte[_format.ChunkSize - 16];
              tempBytes.AddRange(dummy);
            }
            tempBytes.AddRange(_data.GetBytes());
            _rawData = tempBytes.ToArray();
            f.Write(_rawData, 0, _rawData.Length);
            //            foreach (byte b in _rawData)
            //              f.WriteByte(b);
            if (_guano != null)
            {
              byte[] b = _guano.GetBytes();
              f.Write(b, 0, b.Length);
            }
          }
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("error writing WAV file: " + _fName + " " + ex.ToString(), enLogType.ERROR);
        retVal = 1;
      }
      return retVal;
    }


    //
    // converts WAV samples to a raw byte array that can be played with NAUDIO
    //
    private void convertToRawData()
    {
      try
      {
        List<Byte> tempBytes = new List<byte>();
        tempBytes.AddRange(_data.GetBytes());
        _rawData = tempBytes.ToArray();
      }
      catch (Exception ex)
      {
        DebugLog.log("error writing WAV file to memory stream: " + ex.ToString(), enLogType.ERROR);
      }
    }

    public int importRaw(string file, RawImportParams pars)
    {
      if (!File.Exists(file))
      {
        DebugLog.log($"import raw failed, file {file} doesn't exist", enLogType.ERROR);
        return 1;
      }

      if (pars.Channels > 1)
      {
        DebugLog.log($"import raw failed for file {file}: more than one channel currently not supported", enLogType.ERROR);
        return 2;
      }
      _format.Frequency = pars.SampleRate;
      _format.Channels = pars.Channels;
      _format.BitsPerSample = pars.BitsPerSample;

      _rawData = File.ReadAllBytes(file);

      int cnt = _rawData.Length / (_format.BitsPerSample / 8 / _format.Channels);
      _data.AddSampleData(_rawData, 0, cnt, _format.BitsPerSample, _format.Channels);
      _isInitialized = true;
      return 0;
    }

    public int importFlac(string file, bool chanR)
    {
      int retVal = 0;
      if (!File.Exists(file))
      {
        DebugLog.log($"import flac failed, file {file} doesn't exist", enLogType.ERROR);
        return 1;
      }

      using (FlacReader flac = new FlacReader(file))
      {
        var sampleProvider = flac.ToSampleProvider();

        List<float> samplesL = new List<float>();
        List<float> samplesR = new List<float>();
        float[] buffer = new float[sampleProvider.WaveFormat.SampleRate];
        int samplesRead;
        Span<float> span = new Span<float>(buffer);

        while ((samplesRead = sampleProvider.Read(span)) > 0)
        {
          if (flac.WaveFormat.Channels == 2)
          {
            for (int i = 0; i < samplesRead; i += 2)
            {

              samplesL.Add(buffer[i]);
              samplesR.Add(buffer[i + 1]);
            }
          }
          else
          {
            for (int i = 0; i < samplesRead; i++)
              samplesR.Add(buffer[i]);
          }
        }
        if ((flac.WaveFormat.Channels == 2) && !chanR)
          _data.AddSampleData(samplesL.ToArray(), 0, samplesL.Count);
        else
          _data.AddSampleData(samplesR.ToArray(), 0, samplesR.Count);
        _format.Frequency = (uint)sampleProvider.WaveFormat.SampleRate;
        _format.Channels = 1;  // (ushort)sampleProvider.WaveFormat.Channels;
        _format.BitsPerSample = 16;
        _isInitialized = true;
      }
      return retVal;
    }

    /// <summary>
    /// split a wav file into parts of equal length (name_000.wav, name_001.wav...).
    /// The last part contains the remaining samples.
    /// </summary>
    /// <param name="name">full name of the wav file</param>
    /// <param name="splitLength">length of a part [s]</param>
    /// <param name="removeOriginal">remove the original file if all parts could be written</param>
    /// <returns>0: ok</returns>
    public static int splitWav(string name, double splitLength, bool removeOriginal)
    {
      const int MIN_REST = 1024;   // a shorter rest [samples] is added to the last part
      WavFile wav = new WavFile();
      if (wav.readFile(name) != 0)
        return 1;
      int sampleRate = (int)wav.FormatChunk.Frequency;
      int sampleCnt = wav.AudioSamples.Length;
      int partLen = (int)(splitLength * sampleRate);
      if ((partLen <= 0) || (sampleCnt == 0))
      {
        DebugLog.log($"unable to split WAV file: {name}, split length: {splitLength}, samples: {sampleCnt}", enLogType.ERROR);
        return 2;
      }
      int cnt = sampleCnt / partLen;
      if (((sampleCnt - cnt * partLen) > MIN_REST) || (cnt == 0))
        cnt++;

      int retVal = 0;
      for (int i = 0; i < cnt; i++)
      {
        int idxStart = i * partLen;
        int idxEnd = (i == (cnt - 1)) ? sampleCnt - 1 : idxStart + partLen - 1;
        WavFile splitWav = new WavFile();
        splitWav.createFile(sampleRate, idxStart, idxEnd, wav.AudioSamples);
        if (wav.Guano != null)
          splitWav.addGuanoMetaData(wav, (double)idxStart / sampleRate, (double)(idxEnd - idxStart + 1) / sampleRate);
        string fName = Path.Combine(Path.GetDirectoryName(name) ?? "", Path.GetFileNameWithoutExtension(name) + "_" + i.ToString("000") + AppParams.EXT_WAV);
        if (splitWav.saveFileAs(fName) != 0)
          retVal = 3;
      }
      if (removeOriginal && (retVal == 0) && File.Exists(name))
        File.Delete(name);
      return retVal;
    }

    public void createFile(ushort chanCount, int sampleRate, int idxStart, int idxEnd, double[] left, double[]? right = null)
    {
      _header = new WaveHeader();
      _format = new FormatChunk(chanCount, (uint)sampleRate);
      _data = new DataChunk();
      List<Byte> tempBytes = new List<byte>();

      _data.AddSampleData(left, idxStart, idxEnd);

      tempBytes.AddRange(_header.GetBytes());
      tempBytes.AddRange(_format.GetBytes());
      tempBytes.AddRange(_data.GetBytes());
      _rawData = tempBytes.ToArray();
      _isInitialized = true;
    }

    public void createFile(int sampleRate, int idxStart, int idxEnd, short[] left)
    {
      _header = new WaveHeader();
      _format = new FormatChunk(1, (uint)sampleRate);
      _data = new DataChunk();
      List<Byte> tempBytes = new List<byte>();

      _data.AddSampleData(left, idxStart, idxEnd);

      tempBytes.AddRange(_header.GetBytes());
      tempBytes.AddRange(_format.GetBytes());
      tempBytes.AddRange(_data.GetBytes());
      _rawData = tempBytes.ToArray();
      _isInitialized = true;
    }

    public void createSineWave(double freqHz, int sampleRate, double amplitude, double offs)
    {
      double[] vals = new double[sampleRate];
      for (int i = 0; i < sampleRate; i++)
        vals[i] = amplitude * Math.Sin(i * freqHz * 2 * Math.PI / sampleRate) + offs;
      createFile(1, sampleRate, 0, vals.Length - 1, vals);
    }

    public void addGuanoMetaData(BatRecord rec, int timeExpFactor)
    {
      if (_guano == null)
        _guano = new Guano();
      _guano.createMetaData(rec, timeExpFactor);
    }

    /// <summary>
    /// copy the Guano data of a recording to a part of this recording
    /// </summary>
    /// <param name="wav">original recording</param>
    /// <param name="offset">start of the part within the recording [s]</param>
    /// <param name="duration">length of the part [s]</param>
    public void addGuanoMetaData(WavFile wav, double offset, double duration)
    {
      addGuanoMetaData(wav);
      _guano!.adjustToPart(offset, duration);
    }

    public void addGuanoMetaData(Guano guano)
    {
      if (_guano == null)
        _guano = new Guano();
      _guano.copyMetaData(guano);
    }

    public void addGuanoMetaData(Guano guano, double offset, double duration)
    {
      addGuanoMetaData(guano);
      _guano!.adjustToPart(offset, duration);
    }

    public void addGuanoMetaData(WavFile wav)
    {
      if (_guano == null)
        _guano = new Guano();
      _guano.copyMetaData(wav);
    }

    public void updateGuanoFromItems()
    {
      _guano?.writeDataToChunk();
    }

    public void pause()
    {
      if ((_rawData != null) && (_outputDevice != null))
      {
        if (_outputDevice.PlaybackState == PlaybackState.Playing)
        {
          _outputDevice.Pause();
          _playbackState = PlaybackState.Paused;
        }
      }
    }

    public void play_HET(ushort chanCount, int sampleRate, double f_HET, int idxStart, int idxEnd, double[] left, double[]? right = null, double playPosition = 0.0)
    {
      if (_playbackState != PlaybackState.Paused)
      {
        createFile(chanCount, sampleRate, idxStart, idxEnd, left, right);
        applyHetFrequency(f_HET);
        convertToRawData();
      }
      else
      {
        if ((_outputDevice != null) && (_rawStream != null))
        {
          if (_outputDevice.PlaybackState == PlaybackState.Paused)
          {
            double length = (double)_data.WaveData.Length / _format.Frequency;
            int pos = (int)(playPosition / length * _rawStream.Length);
            _rawStream.Position = pos;
          }
        }
      }
      play();
    }

    public void play(ushort chanCount, int sampleRate, int idxStart, int idxEnd, double[] left, double[]? right = null, double playPosition = 0.0)
    {
      if (_playbackState != PlaybackState.Paused)
      {
        createFile(chanCount, sampleRate, idxStart, idxEnd, left, right);
        convertToRawData();
      }
      else
      {
        if ((_outputDevice != null) && (_rawStream != null))
        {
          if (_outputDevice.PlaybackState == PlaybackState.Paused)
          {
            double length = (double)_data.WaveData.Length / _format.Frequency;
            int pos = (int)(playPosition / length * _rawStream.Length);
            _rawStream.Position = pos;
          }
        }
      }
      play();
    }

    public void play()
    {
      try
      {

        if (_rawData != null)
        {
          if (_outputDevice == null)
          {
            _outputDevice = new WaveOut();
            _outputDevice.PlaybackStopped += OnPlaybackStopped;
          }
          if (_rawStream == null)
          {
            WaveFormat fmt = new WaveFormat((int)_format.Frequency, _format.BitsPerSample, _format.Channels);
            _memStream = new MemoryStream(_rawData);
            _rawStream = new RawSourceWaveStream(_memStream, fmt);
            _sampleProvider = new Pcm16BitToSampleProvider(_rawStream);
            _outputDevice.Init(_sampleProvider);
          }
          _playbackState = PlaybackState.Playing;
          _outputDevice.Play();
        }
      }
      catch (Exception ex)
      {
        DebugLog.log("could not play wav:" + ex.ToString(), enLogType.ERROR);
      }
    }

    public static string retrieveRecorderId(string wavName)
    {
      string retVal = "";
      WavFile wav = new WavFile();
      wav.readFile(wavName);
      if (wav.Guano != null)
      {
        GuanoItem? it = wav.Guano.getField("Song Meter|Prefix", "WA");
        if (it != null)
          retVal = it.Value;
      }
      retVal = retVal.Replace('(', '_');
      retVal = retVal.Replace(')', '_');
      return retVal;
    }
    public double calcEffVoltage(double tStart = 0, double tEnd = 20, bool ac = true)
    {
      double retVal = 0;
      int iStart = timeToIndex(tStart);
      int iEnd = timeToIndex(tEnd);
      short mean = ac ? calcMean(iStart, iEnd) : (short)0;

      double sum = 0;
      double dt = 1.0 / (double)_format.Frequency;
      double t = _data.WaveData.Length / _format.Frequency;
      for (int i = iStart; i < iEnd; i++)
        sum += (long)(_data.WaveData[i] - mean) * (long)(_data.WaveData[i] - mean) * dt;

      retVal = Math.Sqrt(t * (double)(sum)) / 32768;

      return retVal;
    }
    public void stop()
    {
      _outputDevice?.Stop();
      _playbackState = PlaybackState.Stopped;
      Thread.Sleep(20);
    }

    public short calcMean(int iStart, int iEnd)
    {
      short retVal = 0;
      long sum = 0;
      for (int i = iStart; i < iEnd; i++)
        sum += _data.WaveData[i];

      retVal = (short)(sum / (iEnd - iStart));
      return retVal;
    }

    /// <summary>
    /// calculates SNR: search max. Amplitude between tStart and tEnd and the go to next minimum
    /// </summary>
    /// <param name="tStart"></param>
    /// <param name="tEnd"></param>
    /// <param name="width"></param>
    /// <returns></returns>
    public double calcSnr(double tStart, double tEnd, double width = 0.001)
    {
      double retVal = 0;
      int idx = (int)(tStart * _format.Frequency);
      int wSlice = (int)(width * _format.Frequency);
      int idxEnd = (int)(tEnd * _format.Frequency);
      if (idxEnd >= _data.WaveData.Length)
        idxEnd = _data.WaveData.Length - 1;
      double max = 0;

      while (idx < idxEnd)
      {
        double sum = calcSlicePower(ref idx, wSlice);
        if (sum > max)
          max = sum;
      }
      double min = max;

      bool backW = idx > (_data.WaveData.Length / 2);
      while ((idx < (_data.WaveData.Length - wSlice)) && (idx > 6 * wSlice))
      {
        if (backW)
          idx -= 6 * wSlice;
        double sum = calcSlicePower(ref idx, 3 * wSlice);
        if (sum < min)
          min = sum;
        else
          break;
      }

      if (min != 0)
        retVal = 10 * Math.Log10(max / min);
      return retVal;
    }


    private double calcSlicePower(ref int idx, int wSlice)
    {
      int idxNextSlice = idx + wSlice;
      if (idxNextSlice >= _data.WaveData.Length)
        idxNextSlice = _data.WaveData.Length - 1;
      double sum = 0;
      while (idx < idxNextSlice)
      {
        sum += _data.WaveData[idx] * _data.WaveData[idx];
        idx++;
      }
      return sum / wSlice;
    }



    private int timeToIndex(double t)
    {
      int retVal = (int)(t * _format.Frequency);
      if (retVal < 0)
        retVal = 0;
      if (retVal >= _data.WaveData.Length)
        retVal = _data.WaveData.Length - 1;
      return retVal;
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs? args)
    {
      try
      {
        _outputDevice?.Dispose();
        _outputDevice = null;
        _rawStream?.Dispose();
        _rawStream = null;
        _memStream?.Dispose();
        _memStream = null;
        _sampleProvider = null;
        stop();
      }
      catch (Exception ex)
      {
        DebugLog.log("error stopping WAV play: " + ex.ToString(), enLogType.ERROR);
      }
    }


    private void applyHetFrequency(double f_HET)
    {
      for (int i = 0; i < AudioSamples.Length; i++)
      {
        double s = Math.Sin(f_HET / _format.Frequency * i * 2 * Math.PI);
        AudioSamples[i] = (short)(s * AudioSamples[i]);
      }
    }
  }
}
