using libParser;
using Xunit;

namespace BatInspectorTests
{
  public class ParserTests
  {
    [Theory]
    [InlineData("substr(\"ABCDE\",0,2)", "AB")]
    [InlineData("substr(\"ABCDE\",3,2)", "DE")]
    [InlineData("cast(2.5,\"INT\")", "2")]
    [InlineData("1+3+4", "8")]
    [InlineData("-1+3+4", "6")]
    [InlineData("-5.0*(3.1 + 2.9)", "-30.0000")]
    [InlineData("a=0d22-11-10T13:45:00", "0d22-11-10T13:45:00")]
    [InlineData("0d22-11-10T13:45:00 + 60", "0d22-11-10T13:46:00")]
    [InlineData("0d22-11-10T13:45:00 - 2", "0d22-11-10T13:44:58")]
    [InlineData("0d22-11-10T13:45:00 < 0d22-11-10T13:46:00", "TRUE")]
    [InlineData("0d22-11-10T13:45:00 < 0d22-11-10T13:44:00", "FALSE")]
    [InlineData("0d22-11-10T13:45:00 < 0d22-11-10T13:45:00", "FALSE")]
    [InlineData("0d22-11-10T13:45:00 > 0d22-11-10T13:46:00", "FALSE")]
    [InlineData("0d22-11-10T13:45:00 > 0d22-11-10T13:44:00", "TRUE")]
    [InlineData("0d22-11-10T13:45:00 > 0d22-11-10T13:45:00", "FALSE")]
    [InlineData("1 + 4i + 2 - 2i", "3.0000 + 2.0000i")]
    [InlineData("0t13:45:00 > 0t13:44:00", "TRUE")]
    [InlineData("0t13:45:00 - 0t13:41:00", "0t00:04:00")]
    [InlineData("tod(\"0d22-11-10T17:48:22\")", "0t17:48:22")]
    [InlineData("0t13:45:00 + 0t01:01:02", "0t14:46:02")]
    [InlineData("0d22-11-10T13:45:00 - 0t02:00:01", "0d22-11-10T11:44:59")]
    [InlineData("indexOf(\"abcdef\",\"cde\")", "2")]
    [InlineData("indexOf(\"abcdef\",\"efg\")", "-1")]
    [InlineData("strListCnt(\"abc;def;ghi\")", "3")]
    [InlineData("strListItem(\"abc;def;ghi\",1)", "def")]
    [InlineData("replace(\"PAUR(56%)\",\"(\",\"](\")", "PAUR](56%)")]
    public void validFormula(string formula, string expected)
    {
      Expression exp = new Expression(null);
      Assert.Equal(expected, exp.parseToString(formula));
      Assert.Equal(0u, exp.Errors);
    }

    [Theory]
    [InlineData("substr(\"ABCDE\",4,2)", "ARG2_OUT_OF_RANGE")]
    [InlineData("a=0d22+11-10T13:45:00", "BAD_TOKEN")]
    [InlineData("strListItem(\"abc;def;ghi\",3)", "ARG2_OUT_OF_RANGE")]
    public void invalidFormula(string formula, string expectedError)
    {
      Expression exp = new Expression(null);
      Assert.Equal(expectedError, exp.parseToString(formula));
      Assert.NotEqual(0u, exp.Errors);
    }
  }
}
