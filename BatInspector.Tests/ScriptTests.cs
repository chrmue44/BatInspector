using System.Globalization;
using System.IO;
using BatInspector;
using libParser;
using libScripter;
using Xunit;

namespace BatInspectorTests
{
  public class ScriptTests
  {
    static ScriptRunner createRunner()
    {
      ProcessRunner proc = new ProcessRunner();
      string wrkDir = Path.Combine(AppContext.BaseDirectory, "TestData", "scripts");
      return new ScriptRunner(ref proc, wrkDir, null);
    }

    static void run(ScriptRunner scr, string scriptName, bool initVars = false)
    {
      // execute in foreground, otherwise the results are not yet available
      scr.runScript(TestFiles.get("scripts", scriptName), false, initVars);
    }

    [Theory]
    [InlineData("55", "34", "\"AlowBhigh\"", "\"AlowBhigh\"")]
    [InlineData("55", "32", "\"AlowBlow\"", "\"AlowBlow\"")]
    [InlineData("101", "34", "\"AhighBhigh\"", "\"AhighBhigh\"")]
    [InlineData("101", "33", "\"AhighBlow\"", "\"AhighBhigh\"")]
    public void ifElse(string a, string b, string result, string res2)
    {
      ScriptRunner scr = createRunner();
      scr.SetVariable("A", a);
      scr.SetVariable("B", b);
      run(scr, "test_if.scr");
      Assert.Equal(result, scr.getVariable("Result"));
      Assert.Equal(res2, scr.getVariable("Res2"));
    }

    [Theory]
    [InlineData("9", "0", "9")]
    [InlineData("23", "0", "23")]
    [InlineData("9", "1", "5")]
    [InlineData("23", "1", "5")]
    public void whileLoop(string limit, string b, string sum)
    {
      ScriptRunner scr = createRunner();
      scr.SetVariable("Limit", limit);
      scr.SetVariable("b", b);
      run(scr, "test_while.scr");
      Assert.Equal(sum, scr.getVariable("sum"));
    }

    // a second run with the same runner must not be influenced by the first one
    [Fact]
    public void runnerIsReusable()
    {
      ScriptRunner scr = createRunner();
      scr.SetVariable("Limit", "9");
      scr.SetVariable("b", "1");
      run(scr, "test_while.scr");
      Assert.Equal("5", scr.getVariable("sum"));
      scr.SetVariable("Limit", "23");
      scr.SetVariable("b", "0");
      run(scr, "test_while.scr");
      Assert.Equal("23", scr.getVariable("sum"));
    }

    [Fact]
    public void forLoop()
    {
      ScriptRunner scr = createRunner();
      run(scr, "test_for.scr");
      Assert.Equal("12", scr.getVariable("sum1"));
      Assert.Equal("0", scr.getVariable("sum2"));
    }

    [Fact]
    public void csvFunctions()
    {
      ScriptRunner scr = createRunner();
      run(scr, "test_csv.scr", true);
      Assert.Equal("23", scr.getVariable("c23"));
      Assert.Equal("123", scr.getVariable("c123"));
      Assert.Equal("43", scr.getVariable("c43"));
      Assert.Equal("55", scr.getVariable("c55"));
      Assert.Equal("62", scr.getVariable("c62"));
    }

    static AnyType parseGeo(string function, string furtherArgs = "")
    {
      double[] box = Utils.getGeoBoundingBox(52.3, 8.2, 100);
      string args = string.Join(",", box.Select(v => v.ToString(CultureInfo.InvariantCulture)));
      Expression exp = new Expression(null);
      exp.addMethodList(new MthdListScript(""));
      AnyType result = exp.parse($"{function}({args}{furtherArgs})");
      Assert.Equal(0u, exp.Errors);
      return result;
    }

    [Fact]
    public void calcDistance()
    {
      AnyType result = parseGeo("calcDistance");
      Assert.Equal(AnyType.tType.RT_FLOAT, result.getType());
      Assert.InRange(result.getFloat(), 282.5, 283.5);
    }

    [Theory]
    [InlineData(300, true)]
    [InlineData(200, false)]
    public void isNear(int dist, bool expected)
    {
      AnyType result = parseGeo("isNear", "," + dist.ToString());
      Assert.Equal(AnyType.tType.RT_BOOL, result.getType());
      Assert.Equal(expected, result.getBool());
    }
  }
}
