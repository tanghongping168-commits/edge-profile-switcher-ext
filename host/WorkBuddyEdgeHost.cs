using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

internal static class WorkBuddyEdgeHost
{
    private const string PlatformUrl = "https://open.workbuddy.cn/";
    private const string LoginUrl = PlatformUrl + "login/?platform=open&state=0";
    private const int RestoreWindow = 9;
    private static readonly string InstallPath = AppDomain.CurrentDomain.BaseDirectory;
    private static readonly string AccountsPath = Path.Combine(InstallPath, "accounts.json");
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

    private static void Main()
    {
        using (var input = new BinaryReader(Console.OpenStandardInput()))
        using (var output = new BinaryWriter(Console.OpenStandardOutput()))
        {
            object response;
            try
            {
                // Edge frames each UTF-8 JSON message with a four-byte length.
                int length = input.ReadInt32();
                if (length < 1 || length > 4096) throw new HostError("failed");
                byte[] payload = input.ReadBytes(length);
                if (payload.Length != length) return;
                var request = Json.Deserialize<Request>(Utf8.GetString(payload));
                response = HandleWithLock(request);
            }
            catch (EndOfStreamException)
            {
                return;
            }
            catch (HostError error)
            {
                response = new { ok = false, error = error.Message };
            }
            catch (Exception)
            {
                response = new { ok = false, error = "failed" };
            }

            byte[] reply = Utf8.GetBytes(Json.Serialize(response));
            output.Write(reply.Length);
            output.Write(reply);
        }
    }

    private static object HandleWithLock(Request request)
    {
        using (var mutex = new Mutex(false, @"Local\WorkBuddyEdgeSwitcher.Accounts"))
        {
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(5))) throw new HostError("busy");
            }
            catch (AbandonedMutexException)
            {
                // The interrupted process left either the old or the new accounts file in place.
            }

            try
            {
                return Handle(request);
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }
    }

    private static object Handle(Request request)
    {
        if (request == null) throw new HostError("failed");
        var accounts = File.Exists(AccountsPath)
            ? Json.Deserialize<List<Account>>(File.ReadAllText(AccountsPath, Utf8))
            : new List<Account>();

        switch (request.Type)
        {
            case "list":
                return AccountList(accounts);
            case "add":
                var newAccount = new Account
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = ValidateName(accounts, request.Name, null)
                };
                accounts.Add(newAccount);
                SaveAccounts(accounts);
                return AccountList(accounts, newAccount.Id);
            case "rename":
                var renamed = FindAccount(accounts, request.Id);
                renamed.Name = ValidateName(accounts, request.Name, renamed.Id);
                SaveAccounts(accounts);
                return AccountList(accounts);
            case "open":
                var account = FindAccount(accounts, request.Id);
                if (OpenAccount(account)) SaveAccounts(accounts);
                return new { ok = true };
            default:
                throw new HostError("failed");
        }
    }

    private static object AccountList(List<Account> accounts, string id = null)
    {
        return new { ok = true, id = id, accounts = accounts.Select(account => new
        {
            id = account.Id,
            name = account.Name
        }).ToArray() };
    }

    private static Account FindAccount(List<Account> accounts, string id)
    {
        Guid parsed;
        if (!Guid.TryParseExact(id, "N", out parsed) || id != parsed.ToString("N"))
            throw new HostError("missing_account");
        var account = accounts.Find(item => item.Id == id);
        if (account == null) throw new HostError("missing_account");
        return account;
    }

    private static string ValidateName(List<Account> accounts, string candidate, string editedId)
    {
        var name = (candidate ?? "").Trim();
        if (name.Length == 0 || name.Length > 36 || name.Any(char.IsControl))
            throw new HostError("invalid_name");
        if (accounts.Any(item => item.Id != editedId &&
            name.Equals(item.Name, StringComparison.OrdinalIgnoreCase)))
            throw new HostError("duplicate_name");
        return name;
    }

    private static void SaveAccounts(List<Account> accounts)
    {
        string temporaryPath = AccountsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, Json.Serialize(accounts), Utf8);
            if (File.Exists(AccountsPath)) File.Replace(temporaryPath, AccountsPath, null);
            else File.Move(temporaryPath, AccountsPath);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    // Returns true when a new Edge process was started and its identity should be saved.
    private static bool OpenAccount(Account account)
    {
        const string policyPath = @"SOFTWARE\Policies\Microsoft\Edge";
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + policyPath, "UserDataDir", null) != null ||
            Registry.GetValue(@"HKEY_CURRENT_USER\" + policyPath, "UserDataDir", null) != null)
            throw new HostError("profile_policy");

        if (TryFocus(account)) return false;

        string profilePath = Path.Combine(InstallPath, "profiles", account.Id);
        string url = File.Exists(Path.Combine(profilePath, "Default", "Preferences")) ? PlatformUrl : LoginUrl;
        var start = new ProcessStartInfo
        {
            FileName = FindEdge(),
            Arguments = "--user-data-dir=\"" + profilePath + "\" --profile-directory=Default " +
                "--no-first-run --restore-last-session \"" + url + "\"",
            // Keep the native messaging pipes in the helper process.
            UseShellExecute = true
        };

        using (var process = Process.Start(start))
        {
            if (process == null) throw new HostError("failed");
            try
            {
                account.BrowserStarted = process.StartTime.ToFileTimeUtc();
                account.BrowserPid = process.Id;
                return true;
            }
            catch (InvalidOperationException)
            {
                // An existing instance can accept the launch and let this process exit.
                return false;
            }
        }
    }

    private static string FindEdge()
    {
        var locations = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        foreach (string location in locations)
        {
            if (String.IsNullOrEmpty(location)) continue;
            string executable = Path.Combine(location, "Microsoft", "Edge", "Application", "msedge.exe");
            if (File.Exists(executable)) return executable;
        }
        throw new HostError("edge_missing");
    }

    private static bool TryFocus(Account account)
    {
        if (account.BrowserPid <= 0) return false;
        try
        {
            using (var process = Process.GetProcessById(account.BrowserPid))
            {
                if (process.StartTime.ToFileTimeUtc() != account.BrowserStarted ||
                    !"msedge".Equals(process.ProcessName, StringComparison.OrdinalIgnoreCase)) return false;
                IntPtr window = process.MainWindowHandle;
                if (window == IntPtr.Zero) return false;
                if (IsIconic(window)) ShowWindowAsync(window, RestoreWindow);
                return SetForegroundWindow(window);
            }
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return false; }
    }

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    private sealed class HostError : Exception
    {
        public HostError(string code) : base(code) { }
    }

    public sealed class Request
    {
        public string Type { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
    }

    public sealed class Account
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int BrowserPid { get; set; }
        public long BrowserStarted { get; set; }
    }
}
