using System.IO;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  /// <summary>
  /// encryption of the API keys. The tests use invented keys, the real key file is not read.
  /// </summary>
  public class CryptTests : IDisposable
  {
    readonly string _dir = Directory.CreateTempSubdirectory("BatInspectorTest").FullName;
    readonly string _oldDir = Directory.GetCurrentDirectory();

    public CryptTests()
    {
      // the encrypted file is written to the current directory
      Directory.SetCurrentDirectory(_dir);

      // libTools.dll generates the key from the content of doc/*DE.pdf in the current directory.
      // Use invented content, so the tests do not depend on the current documentation.
      Directory.CreateDirectory(Path.Combine(_dir, "doc"));
      byte[] content = new byte[25000];
      for (int i = 0; i < content.Length; i++)
        content[i] = (byte)('A' + (i * 7 + i / 26) % 26);
      File.WriteAllBytes(Path.Combine(_dir, "doc", "Test_DE.pdf"), content);
    }

    public void Dispose()
    {
      Directory.SetCurrentDirectory(_oldDir);
      Directory.Delete(_dir, true);
    }

    static string getKey()
    {
      string? key = ExportPlatforms.getKey();   // from libTools.dll
      Assert.False(string.IsNullOrEmpty(key));
      return key!;
    }

    [Theory]
    [InlineData("ABCD123")]
    [InlineData("")]
    [InlineData("Umlaute äöüß and a text that is longer than one AES block")]
    public void encryptAndDecrypt(string text)
    {
      string key = getKey();
      string encrypted = ExportPlatforms.Encrypt(text, key);
      Assert.NotEqual(text, encrypted);
      Assert.Equal(text, ExportPlatforms.Decrypt(encrypted, key));
    }

    [Fact]
    public void generateKeyFile()
    {
      string source = Path.Combine(_dir, "keys.txt");
      File.WriteAllLines(source, new string[] { "clientId=\"testId123\"", "clientSecret=\"testSecret456\"" });
      Assert.NotEqual("", getKey());   // an empty key would be accepted without error
      Assert.Equal(0, ExportPlatforms.genKeyFile(source));

      string content = File.ReadAllText(AppParams.API_KEYS_CRYPT);
      Assert.DoesNotContain("testId123", content);
      Assert.DoesNotContain("testSecret456", content);
      ExportPlatforms.getiNaturalistApiKeys(out string clientId, out string clientSecret);
      Assert.Equal("testId123", clientId);
      Assert.Equal("testSecret456", clientSecret);
    }

    [Theory]
    [InlineData("a=1")]              // one line only
    [InlineData("a=1\nb")]           // no value
    public void invalidKeyFile(string content)
    {
      string source = Path.Combine(_dir, "keys.txt");
      File.WriteAllText(source, content);
      Assert.NotEqual(0, ExportPlatforms.genKeyFile(source));
      Assert.False(File.Exists(AppParams.API_KEYS_CRYPT));
    }

    /// <summary>
    /// create a file with invented API keys
    /// </summary>
    string createSourceFile()
    {
      string source = Path.Combine(_dir, "keys.txt");
      File.WriteAllLines(source, new string[] { "clientId=\"testId123\"", "clientSecret=\"testSecret456\"" });
      return source;
    }

    // Without doc/*DE.pdf the DLL returns an empty key, nothing must be encrypted with it
    [Fact]
    public void missingKeyIsAnErrorWhenEncrypting()
    {
      Directory.Delete(Path.Combine(_dir, "doc"), true);
      Assert.Null(ExportPlatforms.getKey());
      Assert.NotEqual(0, ExportPlatforms.genKeyFile(createSourceFile()));
      Assert.False(File.Exists(AppParams.API_KEYS_CRYPT));
    }

    [Fact]
    public void missingKeyIsAnErrorWhenDecrypting()
    {
      // the encrypted file has to exist, otherwise it would be generated from the real API keys
      Assert.Equal(0, ExportPlatforms.genKeyFile(createSourceFile()));
      Directory.Delete(Path.Combine(_dir, "doc"), true);
      ExportPlatforms.getiNaturalistApiKeys(out string clientId, out string clientSecret);
      Assert.Equal("", clientId);
      Assert.Equal("", clientSecret);
    }
  }
}
