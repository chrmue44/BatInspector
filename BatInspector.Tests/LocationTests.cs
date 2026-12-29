using BatInspector;
using libParser;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// import of positions from text files, occurrence of species at a location
  /// </summary>
  public class LocationTests : IClassFixture<AppFixture>
  {
    public LocationTests(AppFixture app)
    {
      // independent of the order of the tests
      AppParams.Inst.LocFileSettings = new LocFileSettings();
    }

    static void checkPosition(double[] pos, double lat, double lon)
    {
      Assert.InRange(pos[0], lat - 0.00001, lat + 0.00001);
      Assert.InRange(pos[1], lon - 0.00001, lon + 0.00001);
    }

    [Theory]
    [InlineData("JB-___20140908_222847.wav", 49.76643, 8.63371)]
    [InlineData("not_in_list.wav", 0, 0)]
    public void positionFromTxtByFileName(string wavName, double lat, double lon)
    {
      LocFileSettings pars = new LocFileSettings(enLocFileMode.FILE_NAME, colFile: 0, colNS: 1, colLat: 1,
                                                 colWE: 2, colLon: 2, colTime: 0, colDate: -1, delimiter: '\t');
      LocFileTxt loc = LocFileTxt.read(TestFiles.get("20140908", "JB-_gps.txt"), pars);
      checkPosition(loc.getPosition(wavName, DateTime.Now), lat, lon);
    }

    [Theory]
    [InlineData("2024-04-22T01:18:30", 51.605, -3.005)]   // interpolated, W
    [InlineData("2024-04-22T01:30:00", 49.0, 8.1)]        // exact match, E
    [InlineData("2023-04-22T01:30:00", 0, 0)]             // outside of the recorded time
    public void positionFromTxtByTime(string time, double lat, double lon)
    {
      // the parameters are set in the same way as in a script
      Expression exp = new Expression(null);
      exp.addMethodList(new MthdListScript(""));
      exp.parse("setTxtLocfilePars(0,2,4,1,3,5,0,1,\",\")");
      Assert.Equal(0u, exp.Errors);
      Assert.Equal(enLocFileMode.TIME, AppParams.Inst.LocFileSettings.Mode);

      LocFileTxt loc = LocFileTxt.read(TestFiles.get("Peter", "PTG01_Summary.txt"), AppParams.Inst.LocFileSettings);
      checkPosition(loc.getPosition("", DateTime.Parse(time)), lat, lon);
    }

    [Theory]
    [InlineData("BBAR", 49.849, 8.66, true)]     // DA-DI
    [InlineData("RFER", 49.849, 8.66, false)]    // DA-DI
    [InlineData("RFER", 49.483, 9.640, true)]    // Germany
    [InlineData("RFER", 61.523, 8.718, false)]   // Norway
    [InlineData("ENIL", 61.523, 8.718, true)]    // Norway
    [InlineData("MDAU", 51.71, -1.348, true)]    // GB
    [InlineData("MMYO", 51.71, -1.348, false)]   // GB
    public void speciesOccursAtLocation(string species, double lat, double lon, bool expected)
    {
      Assert.Equal(expected, App.Model.Regions.occursAtLocation(species, lat, lon));
    }
  }
}
