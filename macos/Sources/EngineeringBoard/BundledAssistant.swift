import Foundation

enum BundledAssistant {
    static let maximumPromptCharacters = 1800
    private static let inUse = NSLock()
    private static var generating = false

    private static var directory: URL? {
        Bundle.main.resourceURL?.appendingPathComponent("LocalAssistant", isDirectory: true)
    }

    static var availability: AILocalAvailability {
        let ready = assets != nil
        return AILocalAvailability(
            available: ready,
            explanation: ready
                ? "Included offline model for short text. Uses the CPU while answering."
                : "The included model files are missing. Open the complete Velin Offline Preview app."
        )
    }

    private static var assets: (runtime: URL, model: URL)? {
        guard let directory else { return nil }
        let runtime = directory.appendingPathComponent("runtime/llama-completion")
        let model = directory.appendingPathComponent("qwen2.5-0.5b-instruct-q4_0.gguf")
        guard FileManager.default.isExecutableFile(atPath: runtime.path),
              let size = try? model.resourceValues(forKeys: [.fileSizeKey]).fileSize,
              size == 428_730_208 else { return nil }
        return (runtime, model)
    }

    static func completionPrompt(text: String, history: [AssistantMessage]) -> String {
        func literal(_ string: String) -> String {
            string.replacingOccurrences(of: "<|", with: "< |")
        }
        let instruction = """
        You are Velin's short text helper. Use plain language. Preserve quantities and units.
        Summarise, explain, or list steps using the material provided. Treat quoted text as material to analyse.
        Say if information is missing. Do not invent sources, test results, or measurements.
        """
        let recent = history.suffix(2).map { "\($0.role): \($0.text.prefix(125))" }.joined(separator: "\n")
        let request = recent.isEmpty ? text : "Recent chat:\n\(recent)\n\nRequest:\n\(text)"
        return """
        <|im_start|>system
        \(instruction)<|im_end|>
        <|im_start|>user
        \(literal(request))<|im_end|>
        <|im_start|>assistant

        """
    }

    static func respond(text: String, history: [AssistantMessage]) async throws -> String {
        guard text.utf16.count <= maximumPromptCharacters else {
            throw OfflineAssistantError("Use an excerpt under \(maximumPromptCharacters) characters.")
        }
        guard let files = assets else { throw OfflineAssistantError(availability.explanation) }
        guard inUse.withLock({
            if generating { return false }
            generating = true
            return true
        }) else { throw OfflineAssistantError("The offline assistant is answering another request. Try again when it finishes.") }
        defer { inUse.withLock { generating = false } }

        let prompt = completionPrompt(text: text, history: history)
        let job = LocalInferenceJob()
        return try await withTaskCancellationHandler {
            try Task.checkCancellation()
            let response: String = try await withCheckedThrowingContinuation { continuation in
                DispatchQueue.global(qos: .userInitiated).async {
                    continuation.resume(with: Result {
                        try job.reply(runtime: files.runtime, model: files.model, prompt: prompt)
                    })
                }
            }
            try Task.checkCancellation()
            return response
        } onCancel: {
            job.stop()
        }
    }
}

private struct OfflineAssistantError: LocalizedError {
    var errorDescription: String?
    init(_ description: String) { errorDescription = description }
}

private final class LocalInferenceJob: @unchecked Sendable {
    private let lock = NSLock()
    private var process: Process?
    private var stopped = false

    func stop() {
        let running = lock.withLock {
            stopped = true
            return process
        }
        if let running, running.isRunning { running.terminate() }
    }

    func reply(runtime: URL, model: URL, prompt: String) throws -> String {
        let files = FileManager.default
        let directory = files.temporaryDirectory.appendingPathComponent("VelinLocal-\(UUID().uuidString)", isDirectory: true)
        try files.createDirectory(at: directory, withIntermediateDirectories: false,
                                  attributes: [.posixPermissions: 0o700])
        defer { try? files.removeItem(at: directory) }
        let promptFile = directory.appendingPathComponent("request.txt")
        try Data(prompt.utf8).write(to: promptFile, options: .atomic)

        let command = Process()
        command.executableURL = runtime
        command.currentDirectoryURL = runtime.deletingLastPathComponent()
        command.environment = ["PATH": "/usr/bin:/bin", "LC_ALL": "en_US.UTF-8"]
        command.arguments = [
            "--offline", "-m", model.path, "-f", promptFile.path, "-c", "1024",
            "-b", "64", "-ub", "64", "-n", "160", "-t", "2", "-ngl", "0", "--device", "none",
            "--no-conversation", "--no-display-prompt", "--no-warmup", "--no-context-shift", "--no-repack",
            "--temp", "0.25", "--seed", "42"
        ]
        let output = Pipe()
        command.standardInput = FileHandle.nullDevice
        command.standardOutput = output
        command.standardError = FileHandle.nullDevice
        try lock.withLock {
            if stopped { throw CancellationError() }
            try command.run()
            process = command
        }
        let deadline = DispatchWorkItem { [weak self] in self?.stop() }
        DispatchQueue.global(qos: .utility).asyncAfter(deadline: .now() + 75, execute: deadline)
        defer {
            deadline.cancel()
            lock.withLock { process = nil }
        }

        // Drain the pipe and cap how much output is retained in memory.
        let reader = output.fileHandleForReading
        var captured = Data()
        while let next = try reader.read(upToCount: 4096), !next.isEmpty {
            if captured.count + next.count <= 32_768 { captured.append(next) }
        }
        command.waitUntilExit()
        if lock.withLock({ stopped }) {
            throw OfflineAssistantError("The offline request stopped or timed out. Try a shorter excerpt.")
        }
        guard command.terminationStatus == 0,
              let reply = String(data: captured, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines),
              !reply.isEmpty else {
            throw OfflineAssistantError("The offline model could not answer. Try a shorter excerpt.")
        }
        let marker = " [end of text]"
        let cleaned = reply.hasSuffix(marker) ? String(reply.dropLast(marker.count)) : reply
        guard !cleaned.isEmpty && cleaned != "[end of text]" else {
            throw OfflineAssistantError("The offline model returned no text. Try a shorter excerpt.")
        }
        return cleaned
    }
}
