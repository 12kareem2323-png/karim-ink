using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace KarimEldamatyWindows;

internal static class PowerPointSlides
{
    internal const string ExportAdvice = "Export the slides as a PDF in PowerPoint, then open the PDF in Velin.";
    private const int PdfFormat = 32;
    private const int DisableAutomationMacros = 3;
    private const int MsoTrue = -1, MsoFalse = 0;
    private const long SourceLimit = 200L * 1024 * 1024;

    internal static async Task ConvertAsync(string source, string destination)
    {
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Velin could not start the slide converter.");
        var launch = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        };
        launch.ArgumentList.Add("--convert-powerpoint");
        launch.ArgumentList.Add(source);
        launch.ArgumentList.Add(destination);
        using var worker = Process.Start(launch) ?? throw new IOException("Velin could not start the slide converter.");
        var errorText = worker.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try { await worker.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!worker.HasExited) worker.Kill();
            await worker.WaitForExitAsync();
            throw new IOException($"PowerPoint did not finish converting the slides. {ExportAdvice}");
        }
        if (worker.ExitCode != 0 || !File.Exists(destination))
        {
            var reason = (await errorText).Trim();
            throw new IOException(reason.Length == 0 ? ExportAdvice : reason);
        }
    }

    // Runs on the child app's STA thread. The user's PowerPoint session remains open.
    internal static void Export(string source, string destination)
    {
        Validate(source);
        var server = Type.GetTypeFromProgID("PowerPoint.Application");
        if (server is null) throw new InvalidOperationException($"Microsoft PowerPoint desktop is unavailable. {ExportAdvice}");

        object? app = null, presentations = null, deck = null;
        try
        {
            app = Activator.CreateInstance(server) ?? throw new IOException("PowerPoint could not start.");
            dynamic powerPoint = app;
            int previous = powerPoint.AutomationSecurity;
            try
            {
                powerPoint.AutomationSecurity = DisableAutomationMacros;
                presentations = powerPoint.Presentations;
                deck = ((dynamic)presentations).Open(source, MsoTrue, MsoTrue, MsoFalse);
            }
            finally { powerPoint.AutomationSecurity = previous; }
            ((dynamic)deck).SaveAs(destination, PdfFormat, MsoFalse);
        }
        finally
        {
            try { if (deck is not null) ((dynamic)deck).Close(); }
            finally
            {
                Release(deck);
                Release(presentations);
                Release(app);
            }
        }
    }

    private static void Validate(string source)
    {
        if (!Path.GetExtension(source).Equals(".pptx", StringComparison.OrdinalIgnoreCase) ||
            new FileInfo(source).Length is <= 0 or > SourceLimit)
            throw new InvalidDataException($"Choose a PowerPoint .pptx presentation up to 200 MB. {ExportAdvice}");
        using var package = ZipFile.OpenRead(source);
        if (package.GetEntry("[Content_Types].xml") is null || package.GetEntry("ppt/presentation.xml") is null)
            throw new InvalidDataException("The selected file is not a PowerPoint presentation.");
    }

    private static void Release(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);
    }
}
