using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace KarimEldamatyWindows;

internal static class BundledAssistant
{
    internal const int MaximumPromptCharacters = 1_800;
    internal const string ModelName = "Qwen2.5 0.5B";
    private const string ModelFile = "qwen2.5-0.5b-instruct-q4_0.gguf";
    private const int MaximumOutputCharacters = 8_192;
    private static readonly SemaphoreSlim CpuSlot = new(1, 1);
    private static string ResourceDirectory => Path.Combine(AppContext.BaseDirectory, "Resources", "BundledAI");
    private static string Runner => Path.Combine(ResourceDirectory, "runtime", "llama-completion.exe");
    private static string Weights => Path.Combine(ResourceDirectory, ModelFile);
    internal static bool IsAvailable => File.Exists(Runner) && File.Exists(Weights);

    internal static string BuildPrompt(string input, AssistantTask task = AssistantTask.Question)
    {
        AssistantInput.Validate(input, AIBackend.Bundled, task);

        // Do not interpret model role delimiters pasted into the input as conversation boundaries.
        var cleaned = input.Replace("<|", "< |", StringComparison.Ordinal).Replace('\0', ' ');
        return "<|im_start|>system\nYou are Velin's offline study assistant. Answer in the user's language. " +
               "Be concise. Explain calculations step by step when asked. Use the supplied text for summaries. " +
               "Say when information is missing. Never invent measurements, results or sources.\n" +
               AssistantInput.Instruction(task) + "<|im_end|>\n" +
               "<|im_start|>user\n" + cleaned + "<|im_end|>\n<|im_start|>assistant\n";
    }

    internal static async Task<string> GenerateAsync(string input, CancellationToken cancellationToken, AssistantTask task = AssistantTask.Question)
    {
        var prompt = BuildPrompt(input, task);
        if (!IsAvailable)
            throw new InvalidOperationException("The bundled model is missing. Re-extract the complete Velin ZIP, including its Resources folder.");

        await CpuSlot.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var scratch = Directory.CreateTempSubdirectory("VelinAssistant-");
            try
            {
                string promptFile = Path.Combine(scratch.FullName, "request.txt");
                await File.WriteAllTextAsync(promptFile, prompt, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);
                return await GenerateFileAsync(promptFile, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                try { scratch.Delete(recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        finally { CpuSlot.Release(); }
    }

    private static async Task<string> GenerateFileAsync(string promptFile, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = Runner,
            WorkingDirectory = Path.GetDirectoryName(Runner)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("LLAMA_", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(key);

        foreach (var argument in new[]
        {
            "--model", Weights, "--file", promptFile, "--offline", "--device", "none", "--gpu-layers", "0",
            "--ctx-size", "2048", "--threads", "2", "--threads-batch", "2", "--batch-size", "64", "--ubatch-size", "64",
            "--predict", "180", "--no-conversation", "--no-context-shift", "--no-display-prompt",
            "--no-warmup", "--no-repack", "--no-escape", "--simple-io", "--color", "off", "--temp", "0.2"
        })
            start.ArgumentList.Add(argument);

        cancellationToken.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start()) throw new InvalidOperationException("The offline model runner could not be started.");
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException("Windows could not start the offline model runner. Check that the whole Velin x64 ZIP was extracted.");
        }

        var answer = DrainAsync(process.StandardOutput, MaximumOutputCharacters);
        var diagnostic = DrainAsync(process.StandardError, 16_384);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var text = await answer.ConfigureAwait(false);
            var errors = await diagnostic.ConfigureAwait(false);
            if (unchecked((uint)process.ExitCode) == 0xC0000135)
                throw new InvalidOperationException("Windows could not load a required DLL for the offline assistant. " +
                    "Re-extract the complete Velin ZIP and install the Microsoft Visual C++ x64 Redistributable linked in the README.");
            if (errors.Contains("input too long", StringComparison.OrdinalIgnoreCase) ||
                errors.Contains("too many tokens", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("This text is too long for the offline model. Use a shorter excerpt.");
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("The offline model returned no answer. Try a shorter text excerpt.");

            text = text.Trim();
            const string completionMarker = " [end of text]";
            if (text.EndsWith(completionMarker, StringComparison.Ordinal))
                text = text[..^completionMarker.Length].TrimEnd();
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("The offline model returned no text. Try asking a more specific question.");
            return text;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            await Task.WhenAll(answer, diagnostic).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task<string> DrainAsync(StreamReader stream, int limit)
    {
        var result = new StringBuilder();
        var buffer = new char[2_048];
        int count;
        // Keep draining after the display limit so a full pipe cannot block process exit.
        while ((count = await stream.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) != 0)
            result.Append(buffer, 0, Math.Min(count, limit - result.Length));
        return result.ToString();
    }
}
