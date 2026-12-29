using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// data of the recordings for the export to external platforms
  /// </summary>
  public class ExportDataTests : IClassFixture<AppFixture>
  {
    readonly string _dir;

    public ExportDataTests(AppFixture app)
    {
      _dir = app.createTempDir();
    }

    [Theory]
    [InlineData("-2.5 °C", -2.5)]
    [InlineData("0 °C", 0)]
    [InlineData("12.3", 12.3)]
    [InlineData("", 0)]      // not available
    public void metaDataOfRecording(string temperature, double expected)
    {
      const string NAME = "BBAR_20250110_183000";
      File.WriteAllBytes(Path.Combine(_dir, NAME + ".wav"), new byte[0]);   // the content is not needed
      BatRecord rec = new BatRecord();
      rec.DateTime = "2025-01-10T18:30:00";
      rec.Temparature = temperature;
      rec.Humidity = "81.5 %";
      rec.GPS.Position = "49.5 -8.25";
      ElekonInfoFile.write(Path.Combine(_dir, NAME + ".xml"), rec);

      string evaluationPath = "";
      ExportDataJson? data = new SumReport().getListOfDocumentRecordings(_dir, ref evaluationPath);
      Assert.NotNull(data);
      Assert.Equal(1, data!.DocumentFiles.Count);
      ExportDataItem item = data.DocumentFiles[0];
      Assert.Equal(expected, item.Temperature, 6);
      Assert.Equal(81.5, item.Humidity, 6);
      Assert.Equal(49.5, item.Latitude, 6);
      Assert.Equal(-8.25, item.Longitude, 6);
      Assert.Equal("2025-01-10T18:30:00", item.Date);
      Assert.Equal("Barbastella barbastellus", item.SpeciesLatin);
    }
  }
}
