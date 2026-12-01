using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KarimEldamatyWindows;

/// PDFium rasterizes on the CPU. Keep PDF parsing and Direct3D device lifetimes independent.
internal sealed record PdfRasterDocument(string Path, int PageCount)
{
    internal sealed record Page(byte[] Bytes, double Width, double Height);
    private const long MaximumPdfBytes = 200L * 1024 * 1024;
    private static readonly object Pdfium = new();
    private static bool initialized, stopped;

    internal static Task<PdfRasterDocument> OpenAsync(string path, long maximumBytes = MaximumPdfBytes) =>
        Task.Run(() =>
        {
            var fullPath = System.IO.Path.GetFullPath(path);
            using var input = File.OpenRead(fullPath);
            if (input.Length == 0 || input.Length > maximumBytes)
                throw new InvalidDataException($"Choose a non-empty PDF under {maximumBytes / 1048576} MB.");
            var count = WithDocument(input, Native.GetPageCount);
            if (count <= 0) throw new InvalidDataException("This PDF has no pages.");
            return new PdfRasterDocument(fullPath, count);
        });

    internal Task<Page> RenderAsync(int number, int longestEdge) => Task.Run(() =>
    {
        if (number < 1 || number > PageCount) throw new ArgumentOutOfRangeException(nameof(number));
        if (longestEdge is < 1 or > 4096) throw new ArgumentOutOfRangeException(nameof(longestEdge));
        using var input = File.OpenRead(Path);
        var (pixels, pixelWidth, pixelHeight, stride, width, height) =
            WithDocument(input, document => Render(document, number, longestEdge));

        var raster = BitmapSource.Create(pixelWidth, pixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(raster));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        if (stream.Length > 24L * 1024 * 1024) throw new InvalidDataException("The PDF page raster is too large.");
        return new Page(stream.ToArray(), width, height);
    });

    private static (byte[] Pixels, int PixelWidth, int PixelHeight, int Stride, double Width, double Height) Render(
        nint document, int number, int longestEdge)
    {
        var page = Native.LoadPage(document, number - 1);
        if (page == 0) throw new InvalidDataException($"Could not load PDF page {number}.");
        try
        {
            double width = Native.GetPageWidth(page) * (96d / 72);
            double height = Native.GetPageHeight(page) * (96d / 72);
            if (!double.IsFinite(width + height) || Math.Min(width, height) < 1 || Math.Max(width, height) > 30000)
                throw new InvalidDataException("The PDF page has unsupported dimensions.");
            double scale = longestEdge / Math.Max(width, height);
            int pixelWidth = Math.Max(1, (int)Math.Round(width * scale));
            int pixelHeight = Math.Max(1, (int)Math.Round(height * scale));
            var bitmap = Native.CreateBitmap(pixelWidth, pixelHeight, 0);
            if (bitmap == 0) throw new IOException("Could not allocate a PDF page image.");
            try
            {
                Native.Fill(bitmap, 0, 0, pixelWidth, pixelHeight, 0xFFFFFFFF);
                Native.Render(bitmap, page, 0, 0, pixelWidth, pixelHeight, 0, 1);
                int stride = Native.GetStride(bitmap);
                var pixels = new byte[checked(stride * pixelHeight)];
                Marshal.Copy(Native.GetBuffer(bitmap), pixels, 0, pixels.Length);
                return (pixels, pixelWidth, pixelHeight, stride, width, height);
            }
            finally { Native.DestroyBitmap(bitmap); }
        }
        finally { Native.ClosePage(page); }
    }

    private static T WithDocument<T>(FileStream input, Func<nint, T> action)
    {
        if (input.Length is 0 or > MaximumPdfBytes) throw new InvalidDataException("The PDF size is outside the supported limit.");
        lock (Pdfium)
        {
            if (stopped) throw new ObjectDisposedException(nameof(PdfRasterDocument));
            if (!initialized)
            {
                Native.Initialize();
                initialized = true;
            }
            using var mapping = MemoryMappedFile.CreateFromFile(input, null, 0, MemoryMappedFileAccess.Read,
                HandleInheritability.None, leaveOpen: true);
            using var view = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            var pointer = view.SafeMemoryMappedViewHandle.DangerousGetHandle() + (nint)view.PointerOffset;
            var document = Native.LoadDocument(pointer, checked((nuint)input.Length), 0);
            if (document == 0)
            {
                var reason = Native.GetLastError() == 4 ? "The PDF is password protected." : "The PDF could not be opened.";
                throw new InvalidDataException(reason);
            }
            try { return action(document); }
            finally { Native.CloseDocument(document); }
        }
    }

    internal static void Shutdown()
    {
        lock (Pdfium)
        {
            stopped = true;
            if (initialized) Native.Shutdown();
            initialized = false;
        }
    }

    private static partial class Native
    {
        private const string Library = "pdfium.dll";

        [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
        [DllImport(Library, EntryPoint = "FPDF_InitLibrary", ExactSpelling = true)]
        internal static extern void Initialize();
        [DllImport(Library, EntryPoint = "FPDF_DestroyLibrary", ExactSpelling = true)]
        internal static extern void Shutdown();
        [DllImport(Library, EntryPoint = "FPDF_LoadMemDocument64", ExactSpelling = true)]
        internal static extern nint LoadDocument(nint bytes, nuint length, nint password);
        [DllImport(Library, EntryPoint = "FPDF_GetLastError", ExactSpelling = true)]
        internal static extern uint GetLastError();
        [DllImport(Library, EntryPoint = "FPDF_GetPageCount", ExactSpelling = true)]
        internal static extern int GetPageCount(nint document);
        [DllImport(Library, EntryPoint = "FPDF_CloseDocument", ExactSpelling = true)]
        internal static extern void CloseDocument(nint document);
        [DllImport(Library, EntryPoint = "FPDF_LoadPage", ExactSpelling = true)]
        internal static extern nint LoadPage(nint document, int index);
        [DllImport(Library, EntryPoint = "FPDF_GetPageWidthF", ExactSpelling = true)]
        internal static extern float GetPageWidth(nint page);
        [DllImport(Library, EntryPoint = "FPDF_GetPageHeightF", ExactSpelling = true)]
        internal static extern float GetPageHeight(nint page);
        [DllImport(Library, EntryPoint = "FPDF_ClosePage", ExactSpelling = true)]
        internal static extern void ClosePage(nint page);
        [DllImport(Library, EntryPoint = "FPDFBitmap_Create", ExactSpelling = true)]
        internal static extern nint CreateBitmap(int width, int height, int alpha);
        [DllImport(Library, EntryPoint = "FPDFBitmap_FillRect", ExactSpelling = true)]
        internal static extern int Fill(nint bitmap, int x, int y, int width, int height, uint color);
        [DllImport(Library, EntryPoint = "FPDF_RenderPageBitmap", ExactSpelling = true)]
        internal static extern void Render(nint bitmap, nint page, int x, int y, int width, int height, int rotate, int flags);
        [DllImport(Library, EntryPoint = "FPDFBitmap_GetBuffer", ExactSpelling = true)]
        internal static extern nint GetBuffer(nint bitmap);
        [DllImport(Library, EntryPoint = "FPDFBitmap_GetStride", ExactSpelling = true)]
        internal static extern int GetStride(nint bitmap);
        [DllImport(Library, EntryPoint = "FPDFBitmap_Destroy", ExactSpelling = true)]
        internal static extern void DestroyBitmap(nint bitmap);
    }
}
