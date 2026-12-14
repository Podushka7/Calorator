using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Xunit;
using Xunit.Sdk;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Calorator.EndToEnd.Tests;

internal sealed class CaloratorDesktop : IDisposable
{
    private const string MainTitle = "Calorator — дневник питания";
    private const uint ButtonClick = 0x00F5;
    private const uint LeftButtonDown = 0x0201;
    private const uint LeftButtonUp = 0x0202;
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);
    private readonly string _directory = Directory.CreateTempSubdirectory("calorator-e2e-").FullName;
    private Process? _process;

    public AutomationElement Start()
    {
        Assert.True(Environment.UserInteractive, "Calorator E2E tests require an interactive Windows desktop.");
        if (_process is not null)
            throw new InvalidOperationException("Close Calorator before starting it again.");

        string application = Path.Combine(AppContext.BaseDirectory, "Calorator.Interface.exe");
        Assert.True(File.Exists(application), $"Calorator apphost not found: {application}");
        var startInfo = new ProcessStartInfo(application)
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add("--database");
        startInfo.ArgumentList.Add(Path.Combine(_directory, "calorator.db"));
        _process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Calorator process did not start.");
        return WaitForWindow(MainTitle);
    }

    public AutomationElement WaitForWindow(string exactTitle)
    {
        Process process = RunningProcess();
        return WaitUntil(() =>
        {
            nint match = 0;
            EnumWindows((window, _) =>
            {
                GetWindowThreadProcessId(window, out uint processId);
                if (processId != process.Id || !IsWindowVisible(window))
                    return true;

                var title = new StringBuilder(256);
                GetWindowText(window, title, title.Capacity);
                if (title.ToString() != exactTitle)
                    return true;

                match = window;
                return false;
            }, 0);
            return match == 0 ? null : AutomationElement.FromHandle(match);
        }, $"window «{exactTitle}» for process {process.Id}");
    }

    public void Click(AutomationElement root, string exactName)
    {
        AutomationElement button = WaitFor(root,
            element => element.Current.ControlType == ControlType.Button &&
                element.Current.Name == exactName && element.Current.IsEnabled && !element.Current.IsOffscreen,
            $"enabled button «{exactName}»");
        // Post the click so opening a modal dialog cannot block the test's next action.
        Post(button.Current.NativeWindowHandle, ButtonClick);
    }

    public AutomationElement WaitForText(AutomationElement root, string exactText) =>
        WaitFor(root, element => !element.Current.IsOffscreen &&
            (element.Current.Name == exactText || ReadValue(element) == exactText),
            $"visible text «{exactText}»");

    public AutomationElement WaitFor(AutomationElement root, Func<AutomationElement, bool> predicate, string expectation) =>
        WaitUntil(() => Find(root, predicate), expectation);

    public AutomationElement? Find(AutomationElement root, Func<AutomationElement, bool> predicate)
    {
        foreach (AutomationElement element in root.FindAll(TreeScope.Descendants, Condition.TrueCondition))
        {
            if (predicate(element))
                return element;
        }

        return null;
    }

    public string? ReadValue(AutomationElement element) =>
        element.TryGetCurrentPattern(ValuePattern.Pattern, out object pattern) && !element.Current.IsPassword
            ? ((ValuePattern)pattern).Current.Value
            : null;

    public void SetText(AutomationElement edit, string value) =>
        ((ValuePattern)edit.GetCurrentPattern(ValuePattern.Pattern)).SetValue(value);

    public void Select(AutomationElement cell)
    {
        var bounds = cell.Current.BoundingRectangle;
        if (bounds.IsEmpty)
            throw new XunitException("The selected cell has no visible bounds.");

        AutomationElement owner = cell;
        while (owner.Current.NativeWindowHandle == 0)
        {
            owner = TreeWalker.RawViewWalker.GetParent(owner)
                ?? throw new XunitException("No window handle for the data grid.");
        }

        nint window = owner.Current.NativeWindowHandle;
        var point = new ScreenPoint { X = (int)(bounds.Left + bounds.Width / 2), Y = (int)(bounds.Top + bounds.Height / 2) };
        if (!ScreenToClient(window, ref point))
            throw new Win32Exception();
        nint coordinates = (point.Y & 0xFFFF) << 16 | (point.X & 0xFFFF);
        Post(window, LeftButtonDown, 1, coordinates);
        Post(window, LeftButtonUp, 0, coordinates);
    }

    public void Close()
    {
        Process process = RunningProcess();
        if (!process.CloseMainWindow() || !process.WaitForExit((int)WaitLimit.TotalMilliseconds))
            throw new XunitException("Calorator did not close normally.");

        Assert.Equal(0, process.ExitCode);
        process.Dispose();
        _process = null;
    }

    public void Dispose()
    {
        if (_process is { } process)
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit((int)WaitLimit.TotalMilliseconds);
            }
            process.Dispose();
        }

        foreach (string file in Directory.EnumerateFiles(_directory))
            File.Delete(file);
        Directory.Delete(_directory);
    }

    private Process RunningProcess() =>
        _process ?? throw new InvalidOperationException("Start Calorator first.");

    private AutomationElement WaitUntil(Func<AutomationElement?> find, string expectation)
    {
        var timer = Stopwatch.StartNew();
        do
        {
            Process process = RunningProcess();
            if (process.HasExited)
                throw new XunitException($"Calorator exited with code {process.ExitCode} while waiting for {expectation}.");

            try
            {
                if (find() is { } element)
                    return element;
            }
            catch (ElementNotAvailableException)
            {
                // Refreshing a table can replace an element while UI Automation enumerates it.
            }

            Thread.Sleep(100);
        } while (timer.Elapsed < WaitLimit);

        throw new XunitException($"Timed out waiting for {expectation}.");
    }

    private void Post(nint window, uint message, nuint wParam = 0, nint lParam = 0)
    {
        GetWindowThreadProcessId(window, out uint processId);
        if (processId != RunningProcess().Id)
            throw new XunitException("The selected control does not belong to the test process.");

        if (!PostMessage(window, message, wParam, lParam))
            throw new Win32Exception();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        public int X;
        public int Y;
    }

    private delegate bool EnumWindowsCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder title, int maxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ScreenToClient(nint window, ref ScreenPoint point);

    [DllImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    private static extern bool PostMessage(nint window, uint message, nuint wParam, nint lParam);
}
