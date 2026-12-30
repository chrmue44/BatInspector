using System.IO;
using System.Net.Mail;
using System.Text;
using BatInspector;
using Xunit;

namespace BatInspectorTests
{
  public class MailTests : IDisposable
  {
    readonly string _dir = Directory.CreateTempSubdirectory().FullName;

    public void Dispose()
    {
      Directory.Delete(_dir, true);
    }

    // error report, it is opened in the mail client
    [Fact]
    public void saveMailWithAttachment()
    {
      string log = Path.Combine(_dir, "test.log");
      string content = "Fehler: Datei nicht gefunden äöü\r\n";
      File.WriteAllText(log, content);
      string fileName = Path.Combine(_dir, "report.eml");
      using (MailMessage mail = new MailMessage("me@my.home", "receiver@example.org", "error report", "description"))
      {
        mail.Attachments.Add(new Attachment(log));
        mail.Save(fileName);
      }

      string[] lines = File.ReadAllLines(fileName);
      Assert.Equal("X-Unsent: 1", lines[0]);
      Assert.Contains("To: receiver@example.org", lines, StringComparer.OrdinalIgnoreCase);
      Assert.Contains("Subject: error report", lines, StringComparer.OrdinalIgnoreCase);
      Assert.Contains("description", lines);
      Assert.Contains(lines, l => l.Contains("test.log"));
      Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(content)), string.Concat(lines));
      File.Delete(log);     // attached files must not be locked anymore
    }

    [Fact]
    public void saveWithoutUnsentHeader()
    {
      string fileName = Path.Combine(_dir, "report.eml");
      using MailMessage mail = new MailMessage("me@my.home", "receiver@example.org", "subject", "description");
      mail.Save(fileName, false);
      Assert.DoesNotContain("X-Unsent", File.ReadAllText(fileName));
    }
  }
}
