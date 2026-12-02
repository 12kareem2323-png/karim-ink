using System.IO.Pipes;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace KarimEldamatyWindows;

public partial class App : Application
{
    public static string? TestDataDirectory { get; private set; }
    private Mutex? _instance;
    private CancellationTokenSource _stop = new();
    private string _pipeName = "";
    private int verificationExitCode;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--convert-powerpoint", var presentation, var pdf])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { PowerPointSlides.Export(presentation, pdf); Shutdown(0); }
            catch (Exception error) { Console.Error.WriteLine(error.Message); Shutdown(1); }
            return;
        }
        if (e.Args is ["--encode-replay", var encodingDirectory])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                await ReplayEncoderProcess.RunAsync(encodingDirectory);
                Shutdown(0);
            }
            catch (Exception error) { Console.Error.WriteLine(error.Message); Shutdown(1); }
            return;
        }
        if (e.Args.Contains("--safe-graphics")) RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var arguments = e.Args.Where(argument => argument != "--safe-graphics").ToArray();
        bool launchOnly = arguments.FirstOrDefault() == "--launch-check";
        bool checking = launchOnly || arguments.FirstOrDefault() == "--self-test";
        if(checking)TestDataDirectory=Path.Combine(Path.GetTempPath(),"Karim-Windows-SelfTest-"+Guid.NewGuid().ToString("N"));
        WindowsTheme.Load();
        var user = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        _pipeName = "KarimEldamaty-" + user;
        _instance = new Mutex(true,"Local\\" + _pipeName,out bool created);
        if (!created && !checking)
        {
            try { using var pipe = new NamedPipeClientStream(".",_pipeName,PipeDirection.Out,PipeOptions.CurrentUserOnly); await pipe.ConnectAsync(3000); using var writer = new StreamWriter(pipe); await writer.WriteLineAsync(arguments.FirstOrDefault() ?? "activate"); await writer.FlushAsync(); } catch (Exception ex) when(ex is IOException or TimeoutException) { MessageBox.Show("Another copy is still starting. Open it from the taskbar.","Velin"); }
            Shutdown(); return;
        }
        var isolation = checking ? Path.Combine(TestDataDirectory!,"Boards") : null;
        var window = new MainWindow(isolation); MainWindow = window; window.Show();
        window.SourceInitialized += (_,_) => WindowsTheme.ApplyNative(window);
        WindowsTheme.ApplyNative(window);
        await window.InitializeAsync();
        if (arguments.Length > 0 && !checking) await window.OpenArgumentAsync(arguments[0]);
        if (checking)
        {
            int exitCode = 0;
            try
            {
                if (!launchOnly) await WindowsSelfTest.RunAsync(window, arguments.ElementAtOrDefault(1));
                else await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
            catch (Exception error) { Console.Error.WriteLine(error); exitCode = 1; }
            finally
            {
                verificationExitCode = exitCode;
                window.Close();
            }
            return;
        }
        _ = ListenAsync(window);
    }
    private async Task ListenAsync(MainWindow window)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(_pipeName,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token);
                using var reader = new StreamReader(pipe); var request = await reader.ReadLineAsync(_stop.Token);
                if (request is { Length: < 4096 }) await Dispatcher.InvokeAsync(async () => { window.Show(); if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal; window.Activate(); if (request != "activate") await window.OpenArgumentAsync(request); }).Task.Unwrap();
            }
            catch (OperationCanceledException) { break; }
            catch (IOException) { await Task.Delay(200,_stop.Token); }
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        if (TestDataDirectory is not null) e.ApplicationExitCode = verificationExitCode;
        _stop.Cancel();
        _instance?.Dispose();
        MathRecognitionService.Shared.Dispose();
        PdfRasterDocument.Shutdown();
        base.OnExit(e);
    }
}
