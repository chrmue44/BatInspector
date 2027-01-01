using System.Diagnostics;
using System.Globalization;
using System.IO;
using BatInspector;
using libParser;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// positions from gpx files. The times in gpx files are UTC, the times in file names are usually local time.
  /// The tests do not depend on the time zone of the computer
  /// </summary>
  public class GpxTests : IClassFixture<AppFixture>
  {
    // this track point is part of the test file
    static readonly DateTime POINT_UTC = new DateTime(2023, 8, 22, 18, 18, 43, DateTimeKind.Utc);

    readonly string _dir;

    public GpxTests(AppFixture app)
    {
      _dir = app.createTempDir();
    }

    static string TrackName { get { return TestFiles.get("20230822", "Track_2023-08-22_GrubeMessel.gpx"); } }

    static Gpx readTrack()
    {
      Gpx? gpx = Gpx.read(TrackName);
      Assert.NotNull(gpx);
      return gpx;
    }

    /// <summary>
    /// create a track moving from latitude 49 to 50 within one hour
    /// </summary>
    Gpx createTrack(string start, string end)
    {
      string name = Path.Combine(_dir, "track.gpx");
      File.WriteAllText(name, "<?xml version=\"1.0\"?><gpx><metadata/><trk><name>a</name><extensions/><trkseg>" +
        $"<trkpt lat=\"49\" lon=\"8\"><ele>1</ele><time>{start}</time></trkpt>" +
        $"<trkpt lat=\"50\" lon=\"8\"><ele>1</ele><time>{end}</time></trkpt></trkseg></trk></gpx>");
      Gpx? gpx = Gpx.read(name);
      Assert.NotNull(gpx);
      return gpx;
    }

    [Fact]
    public void localTimeAndUtcLeadToSamePosition()
    {
      Gpx gpx = readTrack();
      double[] expected = gpx.getPosition(POINT_UTC);
      Assert.InRange(expected[0], 49.8, 50.0);
      Assert.InRange(expected[1], 8.6, 8.9);
      Assert.Equal(expected, gpx.getPosition(POINT_UTC.ToLocalTime()));
      // e.g. from file name
      Assert.Equal(expected, gpx.getPosition(DateTime.SpecifyKind(POINT_UTC.ToLocalTime(), DateTimeKind.Unspecified)));
    }

    [Fact]
    public void noPositionOutsideOfTrack()
    {
      Assert.Equal(new double[] { 0, 0 }, readTrack().getPosition(POINT_UTC.AddHours(-1)));
      Assert.Equal(new double[] { 0, 0 }, readTrack().getPosition(POINT_UTC.AddHours(2)));
    }

    [Theory]
    [InlineData("2023-08-22T18:00:00Z", "2023-08-22T19:00:00Z")]
    [InlineData("2023-08-22T18:00:00.000Z", "2023-08-22T19:00:00.000Z")]
    [InlineData("2023-08-22T20:00:00+02:00", "2023-08-22T21:00:00+02:00")]
    [InlineData("2023-08-22T18:00:00", "2023-08-22T19:00:00")]
    public void positionIsInterpolated(string start, string end)
    {
      double[] pos = createTrack(start, end).getPosition(new DateTime(2023, 8, 22, 18, 15, 0, DateTimeKind.Utc));
      Assert.Equal(49.25, pos[0], 6);
      Assert.Equal(8, pos[1], 6);
    }

    [Fact]
    public void pointsWithSameTime()
    {
      double[] pos = createTrack("2023-08-22T18:00:00Z", "2023-08-22T18:00:00Z").getPosition(new DateTime(2023, 8, 22, 18, 0, 0, DateTimeKind.Utc));
      Assert.Equal(49, pos[0]);
    }

    // ---------- complete assignment to the recordings of a project ----------

    /// <summary>
    /// create a recording and its info file
    /// </summary>
    /// <param name="time">time used in the file name</param>
    string createRecording(DateTime time, string guano = "")
    {
      string name = Path.Combine(_dir, time.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".wav");
      WavFile wav = new WavFile();
      wav.createFile(48000, 0, 4799, new short[4800]);
      wav.saveFileAs(name);
      if (guano != "")
        GuanoHelper.append(name, guano);
      ElekonInfoFile.create(name, 10, 20, time, "SN01");
      return Path.ChangeExtension(name, ".xml");
    }

    static double[] readPosition(string xmlName)
    {
      return ElekonInfoFile.read(xmlName).GPS.Position.Split(' ').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
    }

    void assignPositions()
    {
      PrjInfo info = new PrjInfo { OverwriteLocation = true, LocSourceGpx = true, GpxFile = TrackName };
      PrjMetaData.replaceLocations(info, _dir, Stopwatch.StartNew());
    }

    static void checkPosition(double[] expected, double[] actual)
    {
      Assert.Equal(expected[0], actual[0], 6);
      Assert.Equal(expected[1], actual[1], 6);
    }

    [Fact]
    public void fileNameIsLocalTime()
    {
      string xml = createRecording(POINT_UTC.ToLocalTime());
      assignPositions();
      checkPosition(readTrack().getPosition(POINT_UTC), readPosition(xml));
    }

    [Theory]
    [InlineData("2023-08-22T18:18:43Z")]
    [InlineData("2023-08-22 20:18:43+02:00")]
    [InlineData("2023-08-22T13:18:43.000-05:00")]    // the recorder was used in another time zone
    public void timeZoneOfGuanoIsPreferred(string timestamp)
    {
      // the time in the file name is not within the track
      string xml = createRecording(new DateTime(2023, 8, 22, 5, 0, 0), $"GUANO|Version:1.0\nTimestamp:{timestamp}\nTE:1\n");
      assignPositions();
      checkPosition(readTrack().getPosition(POINT_UTC), readPosition(xml));
    }

    [Theory]
    [InlineData("Timestamp:2023-08-22T05:00:00\n")]   // no time zone
    [InlineData("Timestamp:unknown\n")]
    [InlineData("")]
    public void guanoWithoutTimeZone(string timestamp)
    {
      string xml = createRecording(POINT_UTC.ToLocalTime(), "GUANO|Version:1.0\n" + timestamp + "TE:1\n");
      assignPositions();
      checkPosition(readTrack().getPosition(POINT_UTC), readPosition(xml));
    }

    [Fact]
    public void positionIsKeptOutsideOfTrack()
    {
      string xml = createRecording(POINT_UTC.ToLocalTime().AddDays(1));
      assignPositions();
      checkPosition(new double[] { 10, 20 }, readPosition(xml));
    }
  }
}
