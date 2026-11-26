using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace MsiRgb;

/// <summary>Scheduled task "msirgb-apply": at logon and after resume from standby, highest privileges, runs --apply.</summary>
public static class Autostart
{
    public const string TaskName = "msirgb-apply";

    public static string Install(string configPath)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("EXE-Pfad unbekannt.");
        string user = WindowsIdentity.GetCurrent().Name;
        string args = $"--apply --config \"{configPath}\" --log --i-know-what-im-doing";
        string Esc(string s) => SecurityElement.Escape(s)!;

        // Resume from sleep/hibernate: System log, Microsoft-Windows-Power-Troubleshooter, Event ID 1
        const string resumeQuery =
            "<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">" +
            "*[System[Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1]]" +
            "</Select></Query></QueryList>";

        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>msirgb: gespeichertes RGB-Profil anwenden (MS-7A32)</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{Esc(user)}</UserId>
                  <Delay>PT15S</Delay>
                </LogonTrigger>
                <EventTrigger>
                  <Enabled>true</Enabled>
                  <Subscription>{Esc(resumeQuery)}</Subscription>
                  <Delay>PT10S</Delay>
                </EventTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{Esc(user)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>true</StartWhenAvailable>
                <ExecutionTimeLimit>PT5M</ExecutionTimeLimit>
                <Enabled>true</Enabled>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{Esc(exe)}</Command>
                  <Arguments>{Esc(args)}</Arguments>
                  <WorkingDirectory>{Esc(Path.GetDirectoryName(exe)!)}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;

        string tmp = Path.Combine(Path.GetTempPath(), $"msirgb-task-{Guid.NewGuid():N}.xml");
        File.WriteAllText(tmp, xml, Encoding.Unicode);
        try
        {
            return Schtasks($"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F") +
                   $"Aufgabe '{TaskName}' angelegt: bei Anmeldung von {user} (+15 s) und nach Standby (+10 s).\n" +
                   $"Aktion: \"{exe}\" {args}";
        }
        finally { File.Delete(tmp); }
    }

    public static string Uninstall() => Schtasks($"/Delete /TN \"{TaskName}\" /F") + $"Aufgabe '{TaskName}' entfernt.";

    private static string Schtasks(string args)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi)!;
        string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"schtasks {args} fehlgeschlagen ({p.ExitCode}): {o.Trim()}");
        return o.Trim() + "\n";
    }
}
