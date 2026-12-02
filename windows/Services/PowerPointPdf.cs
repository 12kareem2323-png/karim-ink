using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Xml;

namespace KarimEldamatyWindows;

internal static class PowerPointPdf
{
    private const long MaxInputBytes = 100 * 1024 * 1024;
    private const int DisableMacros = 3;
    private const int OpenReadOnly = -1;
    private const int No = 0;
    private const int SaveAsPdf = 32;

    [SupportedOSPlatform("windows")]
    internal static Task ExportAsync(string sourcePath, string copyPath, string pdfPath)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            try
            {
                var input = new FileInfo(sourcePath);
                if (input.Length > MaxInputBytes)
                    throw new InvalidDataException("Choose a PowerPoint presentation smaller than 100 MB or export it to PDF first.");
                File.Copy(sourcePath, copyPath);
                ValidatePresentation(copyPath);
                Export(copyPath, pdfPath);
                completion.SetResult();
            }
            catch (COMException error)
            {
                completion.SetException(new IOException(
                    "PowerPoint could not export this presentation. Open it in PowerPoint, save a PDF copy, and open that PDF in Velin.", error));
            }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true, Name = "Velin PowerPoint export" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    internal static void ValidatePresentation(string path)
    {
        using var package = ZipFile.OpenRead(path);
        var contentTypes = package.GetEntry("[Content_Types].xml");
        if (contentTypes is null || contentTypes.Length > 1024 * 1024)
            throw new InvalidDataException("This file is not a supported .pptx presentation.");
        using var input = contentTypes.Open();
        using var xml = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024
        });
        const string slideType = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";
        bool supported = false;
        while (xml.Read())
        {
            if (xml.NodeType != XmlNodeType.Element || xml.LocalName is not ("Override" or "Default")) continue;
            string? type = xml.GetAttribute("ContentType");
            if (type?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true ||
                type?.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) == true)
                throw new InvalidDataException("Export this macro-enabled presentation to PDF before opening it in Velin.");
            if (xml.GetAttribute("PartName") == "/ppt/presentation.xml" && type == slideType) supported = true;
        }
        if (package.Entries.Any(entry => entry.Name.Equals("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Export this macro-enabled presentation to PDF before opening it in Velin.");
        if (!supported || package.GetEntry("ppt/presentation.xml") == null)
            throw new InvalidDataException("This file is not a supported .pptx presentation.");
    }

    [SupportedOSPlatform("windows")]
    private static void Export(string sourcePath, string pdfPath)
    {
        var type = Type.GetTypeFromProgID("PowerPoint.Application")
            ?? throw new InvalidOperationException("Install desktop Microsoft PowerPoint to open .pptx slides directly, or export the presentation to PDF and open that PDF in Velin.");
        object app = Activator.CreateInstance(type)
            ?? throw new InvalidOperationException("Could not start desktop PowerPoint. Open a PDF copy in Velin.");
        object? presentations = null, deck = null;
        dynamic office = app;
        try
        {
            presentations = office.Presentations;
            int previousSecurity = (int)office.AutomationSecurity;
            try
            {
                office.AutomationSecurity = DisableMacros;
                deck = ((dynamic)presentations).Open(sourcePath, OpenReadOnly, No, No);
            }
            finally { office.AutomationSecurity = previousSecurity; }
            ((dynamic)deck).SaveAs(pdfPath, SaveAsPdf, No);
            if (!File.Exists(pdfPath) || new FileInfo(pdfPath).Length < 5)
                throw new IOException("PowerPoint did not produce a PDF.");
        }
        finally
        {
            try { if (deck != null) ((dynamic)deck).Close(); }
            finally
            {
                if (deck != null && Marshal.IsComObject(deck)) Marshal.ReleaseComObject(deck);
                if (presentations != null && Marshal.IsComObject(presentations)) Marshal.ReleaseComObject(presentations);
                if (Marshal.IsComObject(app)) Marshal.ReleaseComObject(app);
            }
        }
    }
}
