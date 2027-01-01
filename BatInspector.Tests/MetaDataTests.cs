using System.Globalization;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  public class MetaDataTests
  {
    [Theory]
    [InlineData("BLA_20250512_225803.wav", "2025-05-12 22:58:03")]
    [InlineData("BLA-20250612_125803.wav", "2025-06-12 12:58:03")]
    [InlineData("BLA-BLA-20240613_025803.wav", "2024-06-13 02:58:03")]
    [InlineData("B1 - N - 20211213_095008.wav", "2021-12-13 09:50:08")]
    [InlineData("20210413_115008.wav", "2021-04-13 11:50:08")]
    public void dateTimeFromFileName(string fileName, string expected)
    {
      DateTime exp = DateTime.ParseExact(expected, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
      Assert.Equal(exp, PrjMetaData.getDateTimeFromFileName(fileName));
    }

    // times in UTC, local times are tested in GpxTests
    [Theory]
    [InlineData(18, 29, 37, 49.9187, 8.7558)]
    [InlineData(18, 43, 19, 49.9185, 8.7583)]
    public void gpxPosition(int hour, int min, int sec, double lat, double lon)
    {
      Gpx? gpx = Gpx.read(TestFiles.get("20230822", "Track_2023-08-22_GrubeMessel.gpx"));
      Assert.NotNull(gpx);
      double[] pos = gpx!.getPosition(new DateTime(2023, 8, 22, hour, min, sec, DateTimeKind.Utc));
      Assert.InRange(pos[0], lat - 0.0001, lat + 0.0001);
      Assert.InRange(pos[1], lon - 0.0001, lon + 0.0001);
    }

    [Theory]
    [InlineData("20230928_195928.wav", 49.8973, 8.6742)]
    [InlineData("20230928_200232.wav", 49.8974, 8.6759)]
    public void kmlPosition(string wavName, double lat, double lon)
    {
      Kml? kml = Kml.read(TestFiles.get("20230928", "Session_20230928_195716.kml"));
      Assert.NotNull(kml);
      kml!.readPositions();
      double[] pos = kml.getPosition(wavName);
      Assert.InRange(pos[0], lat - 0.0001, lat + 0.0001);
      Assert.InRange(pos[1], lon - 0.0001, lon + 0.0001);
    }

    [Theory]
    [InlineData("(SpeciesMan == \"BBAR\") &&  (indexOf(SpeciesAuto,\"?\") >= 0)",
                "(SpeciesMan = 'BBAR') AND  (INSTR(SpeciesAuto,'?') > 0)")]
    [InlineData("(indexOf(SpeciesAuto,\"?\") < 0) && (SpeciesMan == \"BBAR\")",
                "(INSTR(SpeciesAuto,'?') = 0) AND (SpeciesMan = 'BBAR')")]
    [InlineData("(RecTime > \"0d25-04-22T18:00:02\") && (RecTime < \"0d25-04-23T06:10:00\")",
                "(RecTime > '2025-04-22 18:00:02') AND (RecTime < '2025-04-23 06:10:00')")]
    public void translateFilterToMySql(string filter, string expected)
    {
      Assert.Equal(expected, DataBase.translateFilterExpressionToMySQL(filter));
    }

    [Fact]
    public void translateGeoFilterToMySql()
    {
      string res = DataBase.translateFilterExpressionToMySQL("isNear(Latitude,Longitude,52.334,8.123,200)");
      Assert.DoesNotContain("isNear", res);
      Assert.Matches(@"^\(Latitude BETWEEN 52\.33\d* AND 52\.33\d*\s+AND Longitude BETWEEN 8\.12\d* AND 8\.12\d*\)\s*$", res);
    }

    [Fact]
    public void translateMultipleGeoFiltersToMySql()
    {
      string res = DataBase.translateFilterExpressionToMySQL(
        "isNear(Latitude,Longitude,52.334,8.123,200) || isNear(Latitude,Longitude,49.75,8.63,100) || (SpeciesMan == \"BBAR\")");
      Assert.DoesNotContain("isNear", res);
      Assert.Matches(@"^\(Latitude BETWEEN 52\.33[^()]*\)\s+OR \(Latitude BETWEEN 49\.7[^()]*\)\s+OR \(SpeciesMan = 'BBAR'\)$", res);
    }

    // invalid expressions remain unchanged and must not block the program, valid ones are still translated
    [Theory]
    [InlineData("isNear(Latitude,Longitude,200)")]
    [InlineData("isNear()")]
    [InlineData("isNear(Latitude,Longitude,52.334,8.123,200")]
    public void invalidGeoFilterRemainsUnchanged(string filter)
    {
      Assert.Equal(filter, translateWithTimeout(filter));
    }

    [Fact]
    public void validGeoFilterAfterInvalidOne()
    {
      string res = translateWithTimeout("isNear(Latitude,200) || isNear(Latitude,Longitude,52.334,8.123,200)");
      Assert.Matches(@"^isNear\(Latitude,200\) OR \(Latitude BETWEEN 52\.33[^()]*\)\s*$", res);
    }

    static string translateWithTimeout(string filter)
    {
      string res = "";
      Thread thread = new Thread(() => res = DataBase.translateFilterExpressionToMySQL(filter));
      thread.IsBackground = true;
      thread.Start();
      Assert.True(thread.Join(5000), "endless loop in filter: " + filter);
      return res;
    }

    [Theory]
    [InlineData("2025-05-10T22:59:50", "2025-05-10 22:59")]
    [InlineData("25-05-10T22:59:50", "2025-05-10 22:59")]
    [InlineData("10.05.2025 22:59:50", "2025-05-10 22:59")]
    [InlineData("", "0001-01-01 00:00")]
    [InlineData("unknown", "0001-01-01 00:00")]
    public void parseDate(string dateStr, string expected)
    {
      Assert.Equal(expected, PrjMetaData.parseDate(dateStr).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
    }

    // BirdNET: 48 weeks per year, 4 per month, -1: ignore
    [Theory]
    [InlineData("2025-01-01T06:00:00", 1)]
    [InlineData("2025-01-31T06:00:00", 4)]
    [InlineData("2025-02-01T06:00:00", 5)]
    [InlineData("2025-05-07T06:00:00", 17)]
    [InlineData("2025-05-08T06:00:00", 18)]
    [InlineData("2025-12-31T06:00:00", 48)]
    [InlineData("", -1)]
    public void birdnetWeek(string dateTime, int expected)
    {
      BatRecord rec = new BatRecord { DateTime = dateTime };
      ModelBirdnet.getLocationAndWeek(rec, out _, out _, out int week);
      Assert.Equal(expected, week);
    }

    [Theory]
    [InlineData("49.123 8.5", "49.123", "8.5")]
    [InlineData("-33.5 151.2", "-33.5", "151.2")]
    [InlineData("0.000000 0.000000", "-1", "-1")]   // no GPS fix
    [InlineData("", "-1", "-1")]
    public void birdnetLocation(string position, string expectedLat, string expectedLon)
    {
      BatRecord rec = new BatRecord();
      rec.GPS.Position = position;
      ModelBirdnet.getLocationAndWeek(rec, out string lat, out string lon, out _);
      Assert.Equal(expectedLat, lat);
      Assert.Equal(expectedLon, lon);
    }
  }
}
