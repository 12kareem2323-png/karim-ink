import AppKit
import AVFoundation
import AVKit
import Combine
import ImageIO
import SwiftUI
import UniformTypeIdentifiers
import VideoToolbox

struct ReplayTimeline: Codable, Sendable {
    static let maximumDuration = 90 * 60 * 1000
    static let maximumFrames = 54_002
    static let maximumFrameBytes = 768 * 1024 * 1024
    static let video = "preview.mp4"
    static let audio = "microphone.wav"
    static let board = "board.engboard"
    static let metadata = "replay.json"
    static let type = UTType(filenameExtension: "velinreplay") ?? .zip

    var version = 1
    var width = 1280
    var height = 720
    var durationMs: Int
    var frameTimesMs: [Int]
    var audioOffsetMs = 0
    var hasAudio: Bool

    enum CodingKeys: String, CodingKey {
        case version = "Version", width = "Width", height = "Height", durationMs = "DurationMs"
        case frameTimesMs = "FrameTimesMs", audioOffsetMs = "AudioOffsetMs", hasAudio = "HasAudio"
    }

    static func frame(_ number: Int) -> String { String(format: "frames/%05d.jpg", number) }

    func validate() throws {
        guard version == 1, (2...1280).contains(width), (2...720).contains(height), width % 2 == 0, height % 2 == 0,
              (1...Self.maximumDuration).contains(durationMs), (0...durationMs).contains(audioOffsetMs),
              frameTimesMs.first == 0, frameTimesMs.count <= Self.maximumFrames,
              let end = frameTimesMs.last, end <= durationMs,
              zip(frameTimesMs, frameTimesMs.dropFirst()).allSatisfy({ $0.0 < $0.1 }) else {
            throw RecordingFailure("This recording uses an unsupported replay timeline.")
        }
    }
}

struct RecordingFailure: LocalizedError {
    var errorDescription: String?
    init(_ message: String) { errorDescription = message }
}

enum MacReplayArchive {
    static func save(folder: URL, to target: URL) throws {
        let staging = target.deletingLastPathComponent().appendingPathComponent(".\(UUID().uuidString).zip")
        defer { try? FileManager.default.removeItem(at: staging) }
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/ditto")
        process.arguments = ["-c", "-k", "--norsrc", folder.path, staging.path]
        try process.run()
        process.waitUntilExit()
        guard process.terminationStatus == 0 else { throw RecordingFailure("The replay archive could not be saved.") }
        if FileManager.default.fileExists(atPath: target.path) {
            _ = try FileManager.default.replaceItemAt(target, withItemAt: staging)
        } else {
            try FileManager.default.moveItem(at: staging, to: target)
        }
    }

    static func read(_ entry: String, from archive: URL, maxBytes: Int) throws -> Data {
        var data = Data()
        try pipeEntry(entry, from: archive, maxBytes: maxBytes) { data.append($0) }
        return data
    }

    static func extract(_ entry: String, from archive: URL, to destination: URL, maxBytes: Int) throws {
        guard FileManager.default.createFile(atPath: destination.path, contents: nil) else {
            throw RecordingFailure("Could not prepare the replay for playback.")
        }
        do {
            let file = try FileHandle(forWritingTo: destination)
            defer { try? file.close() }
            try pipeEntry(entry, from: archive, maxBytes: maxBytes) { try file.write(contentsOf: $0) }
        } catch {
            try? FileManager.default.removeItem(at: destination)
            throw error
        }
    }

    private static func pipeEntry(_ entry: String, from archive: URL, maxBytes: Int, consume: (Data) throws -> Void) throws {
        let process = Process()
        let pipe = Pipe()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/unzip")
        process.arguments = ["-p", archive.path, entry]
        process.standardOutput = pipe
        process.standardError = FileHandle.nullDevice
        try process.run()
        var count = 0
        let reader = pipe.fileHandleForReading
        defer { try? reader.close() }
        do {
            while let block = try reader.read(upToCount: 64 * 1024), !block.isEmpty {
                count += block.count
                guard count <= maxBytes else { throw RecordingFailure("A recording file is larger than Velin can open.") }
                try consume(block)
            }
        } catch {
            if process.isRunning { process.terminate() }
            throw error
        }
        process.waitUntilExit()
        guard process.terminationStatus == 0, count > 0 else {
            throw RecordingFailure("The replay is missing \(entry).")
        }
    }
}

@MainActor
final class MacCanvasRecorder: ObservableObject {
    @Published private(set) var label = ""
    @Published private(set) var active = false
    @Published private(set) var saving = false
    @Published var error: String?
    @Published var status: String?
    private var view: EngineeringCanvasView?
    private weak var boundCanvas: EngineeringCanvasView?
    private var target: URL?
    private var folder: URL?
    private var timer: Timer?
    private var startTime: TimeInterval = 0
    private var frameTimes: [Int] = []
    private var frameBytes = 0
    private var lastFrame: CanvasRecordingFrameKey?
    private var microphone: AVAudioRecorder?
    private var editable: Board?

    func attach(_ canvas: EngineeringCanvasView) { boundCanvas = canvas }

    func start(withAudio: Bool) async {
        guard !active, !saving, let canvas = boundCanvas else { return }
        let save = NSSavePanel()
        save.title = "Save Velin recording"
        save.allowedContentTypes = [ReplayTimeline.type]
        save.nameFieldStringValue = BoardFile.filename(for: canvas.session.board.title + " recording", extension: "velinreplay")
        guard save.runModal() == .OK, let destination = save.url else { return }
        saving = true
        defer { saving = false }
        let directory = FileManager.default.temporaryDirectory.appendingPathComponent("Velin-\(UUID().uuidString)", isDirectory: true)
        do {
            if withAudio {
                guard await AVCaptureDevice.requestAccess(for: .audio) else {
                    throw RecordingFailure("Allow Velin to use the microphone in System Settings, or record the canvas by itself.")
                }
            }
            try FileManager.default.createDirectory(at: directory.appendingPathComponent("frames"), withIntermediateDirectories: true)
            if withAudio {
                let audio = try AVAudioRecorder(url: directory.appendingPathComponent(ReplayTimeline.audio), settings: [
                    AVFormatIDKey: kAudioFormatLinearPCM, AVSampleRateKey: 48000, AVNumberOfChannelsKey: 1,
                    AVLinearPCMBitDepthKey: 16, AVLinearPCMIsBigEndianKey: false, AVLinearPCMIsFloatKey: false
                ])
                guard audio.record() else { throw RecordingFailure("The microphone could not start.") }
                microphone = audio
            }
            target = destination
            folder = directory
            view = canvas
            editable = canvas.session.board
            frameTimes = []
            frameBytes = 0
            lastFrame = nil
            startTime = ProcessInfo.processInfo.systemUptime
            try capture(at: 0, force: true)
            active = true
            label = withAudio ? "REC · Mic" : "REC"
            let captureTimer = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in
                MainActor.assumeIsolated { self?.tick() }
            }
            timer = captureTimer
            RunLoop.main.add(captureTimer, forMode: .common)
        } catch {
            microphone?.stop()
            microphone = nil
            view = nil
            folder = nil
            target = nil
            try? FileManager.default.removeItem(at: directory)
            self.error = error.localizedDescription
        }
    }

    private var elapsed: Int {
        min(ReplayTimeline.maximumDuration, Int((ProcessInfo.processInfo.systemUptime - startTime) * 1000))
    }

    private func tick() {
        guard active else { return }
        if elapsed >= ReplayTimeline.maximumDuration - 200 || frameBytes >= ReplayTimeline.maximumFrameBytes - 2_048_000
            || frameTimes.count >= ReplayTimeline.maximumFrames - 1 || view?.window == nil {
            Task { await stop() }
            return
        }
        let seconds = elapsed / 1000
        label = String(format: microphone == nil ? "REC %d:%02d" : "REC %d:%02d · Mic", seconds / 60, seconds % 60)
        do { try capture(at: elapsed) }
        catch { self.error = error.localizedDescription; Task { await stop() } }
    }

    private func capture(at time: Int, force: Bool = false) throws {
        guard let view, let folder,
              let first = editable, view.session.board.id == first.id,
              time > (frameTimes.last ?? -1) else { return }
        let key = view.recordingFrameKey
        if !force && lastFrame == key { return }
        guard let image = view.recordingFrame(),
              let jpg = NSBitmapImageRep(cgImage: image).representation(using: .jpeg, properties: [.compressionFactor: 0.76]) else {
            throw RecordingFailure("Velin could not capture the canvas.")
        }
        try jpg.write(to: folder.appendingPathComponent(ReplayTimeline.frame(frameTimes.count)), options: .atomic)
        frameBytes += jpg.count
        frameTimes.append(time)
        lastFrame = key
        editable = view.session.board
    }

    func stop() async {
        guard active, let folder, let target, let previous = editable else { return }
        timer?.invalidate()
        timer = nil
        active = false
        saving = true
        let end = min(elapsed, ReplayTimeline.maximumDuration - 101)
        view?.session.finishActiveInput?()
        try? capture(at: end, force: true)
        microphone?.stop()
        microphone = nil
        var board = editable ?? previous
        board.notes = ""
        board.notionURL = ""
        board.whiteboardURL = ""
        view = nil
        defer {
            saving = false
            label = ""
            try? FileManager.default.removeItem(at: folder)
            self.folder = nil
            self.target = nil
            editable = nil
        }

        do {
            let audio = folder.appendingPathComponent(ReplayTimeline.audio)
            let hasAudio = ((try? audio.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0) > 44
            let index = ReplayTimeline(durationMs: end + 101, frameTimesMs: frameTimes, hasAudio: hasAudio)
            try index.validate()
            try JSONEncoder().encode(index).write(to: folder.appendingPathComponent(ReplayTimeline.metadata))
            try BoardFile.encode(board).write(to: folder.appendingPathComponent(ReplayTimeline.board))
            let videoSaved = try await Task.detached(priority: .utility) {
                let video = folder.appendingPathComponent(ReplayTimeline.video)
                do { try await MacReplayVideo.encode(folder: folder, index: index) }
                catch { try? FileManager.default.removeItem(at: video) }
                try MacReplayArchive.save(folder: folder, to: target)
                func copy(_ source: URL, withExtension suffix: String) {
                    var destination = target.deletingPathExtension().appendingPathExtension(suffix)
                    if FileManager.default.fileExists(atPath: destination.path) {
                        destination = target.deletingPathExtension().appendingPathExtension("\(UUID().uuidString.prefix(8)).\(suffix)")
                    }
                    try? FileManager.default.copyItem(at: source, to: destination)
                }
                let videoSaved = FileManager.default.fileExists(atPath: video.path)
                if videoSaved { copy(video, withExtension: "mp4") }
                if hasAudio { copy(audio, withExtension: "wav") }
                return videoSaved
            }.value
            status = videoSaved ? "Replay and video saved." : "Replay saved. Video encoding was unavailable."
        } catch { self.error = error.localizedDescription }
    }

    func chooseReplay() -> URL? {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [ReplayTimeline.type]
        return panel.runModal() == .OK ? panel.url : nil
    }
}

enum MacReplayVideo {
    static func encode(folder: URL, index: ReplayTimeline) async throws {
        let final = folder.appendingPathComponent(ReplayTimeline.video)
        let silent = index.hasAudio ? folder.appendingPathComponent("silent.mp4") : final
        defer { if index.hasAudio { try? FileManager.default.removeItem(at: silent) } }
        do {
            try await encodeFrames(folder: folder, index: index, to: silent, useHardware: true)
        } catch let error as NSError where error.domain == AVFoundationErrorDomain {
            try? FileManager.default.removeItem(at: silent)
            try await encodeFrames(folder: folder, index: index, to: silent, useHardware: false)
        }
        if index.hasAudio { try await combine(silent, with: folder.appendingPathComponent(ReplayTimeline.audio), output: final) }
    }

    private static func encodeFrames(folder: URL, index: ReplayTimeline, to output: URL, useHardware: Bool) async throws {
        let writer = try AVAssetWriter(outputURL: output, fileType: .mp4)
        let settings: [String: Any] = [AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: index.width,
            AVVideoHeightKey: index.height, AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 2_000_000],
            AVVideoEncoderSpecificationKey: [kVTVideoEncoderSpecification_EnableHardwareAcceleratedVideoEncoder as String: useHardware]]
        let input = AVAssetWriterInput(mediaType: .video, outputSettings: settings)
        let attributes: [String: Any] = [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32ARGB,
            kCVPixelBufferWidthKey as String: index.width, kCVPixelBufferHeightKey as String: index.height,
            kCVPixelBufferCGImageCompatibilityKey as String: true, kCVPixelBufferCGBitmapContextCompatibilityKey as String: true]
        let pixels = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: attributes)
        guard writer.canAdd(input) else { throw RecordingFailure("The video encoder could not start.") }
        writer.add(input)
        guard writer.startWriting() else { throw writer.error ?? RecordingFailure("The video encoder could not start.") }
        writer.startSession(atSourceTime: .zero)
        var completed = false
        defer { if !completed { writer.cancelWriting() } }

        var current = -1
        var buffer: CVPixelBuffer?
        var frame = 0
        for time in stride(from: 0, to: index.durationMs, by: 100) {
            while frame + 1 < index.frameTimesMs.count && index.frameTimesMs[frame + 1] <= time { frame += 1 }
            if current != frame {
                let url = folder.appendingPathComponent(ReplayTimeline.frame(frame)) as CFURL
                guard let file = CGImageSourceCreateWithURL(url, nil), let image = CGImageSourceCreateImageAtIndex(file, 0, nil),
                      let pool = pixels.pixelBufferPool else { throw RecordingFailure("A recorded canvas frame could not be decoded.") }
                var next: CVPixelBuffer?
                guard CVPixelBufferPoolCreatePixelBuffer(nil, pool, &next) == kCVReturnSuccess, let next else {
                    throw RecordingFailure("The video encoder could not allocate a frame.")
                }
                CVPixelBufferLockBaseAddress(next, [])
                let canvas = CGContext(data: CVPixelBufferGetBaseAddress(next), width: index.width, height: index.height,
                    bitsPerComponent: 8, bytesPerRow: CVPixelBufferGetBytesPerRow(next), space: CGColorSpaceCreateDeviceRGB(),
                    bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue)
                canvas?.draw(image, in: CGRect(x: 0, y: 0, width: index.width, height: index.height))
                CVPixelBufferUnlockBaseAddress(next, [])
                guard canvas != nil else { throw RecordingFailure("The encoder could not draw a video frame.") }
                buffer = next
                current = frame
            }

            while !input.isReadyForMoreMediaData {
                guard writer.status == .writing else { throw writer.error ?? RecordingFailure("The video encoder stopped.") }
                try await Task.sleep(for: .milliseconds(5))
            }
            guard let buffer, pixels.append(buffer, withPresentationTime: CMTime(value: Int64(time), timescale: 1000)) else {
                throw writer.error ?? RecordingFailure("The video encoder rejected a canvas frame.")
            }
        }
        writer.endSession(atSourceTime: CMTime(value: Int64(index.durationMs), timescale: 1000))
        input.markAsFinished()
        await writer.finishWriting()
        guard writer.status == .completed else { throw writer.error ?? RecordingFailure("The video did not finish exporting.") }
        completed = true
    }

    private static func combine(_ videoURL: URL, with audioURL: URL, output: URL) async throws {
        let video = AVURLAsset(url: videoURL)
        let audio = AVURLAsset(url: audioURL)
        let composition = AVMutableComposition()
        guard let sourceVideo = try await video.loadTracks(withMediaType: .video).first,
              let sourceAudio = try await audio.loadTracks(withMediaType: .audio).first,
              let videoTrack = composition.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid),
              let audioTrack = composition.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid) else {
            throw RecordingFailure("The video and microphone tracks could not be combined.")
        }
        let videoDuration = try await video.load(.duration)
        let audioDuration = try await audio.load(.duration)
        try videoTrack.insertTimeRange(CMTimeRange(start: .zero, duration: videoDuration), of: sourceVideo, at: .zero)
        try audioTrack.insertTimeRange(CMTimeRange(start: .zero, duration: CMTimeMinimum(videoDuration, audioDuration)),
            of: sourceAudio, at: .zero)
        guard let export = AVAssetExportSession(asset: composition, presetName: AVAssetExportPreset1280x720) else {
            throw RecordingFailure("The video export session could not start.")
        }
        if #available(macOS 15.0, *) {
            try await export.export(to: output, as: .mp4)
        } else {
            export.outputURL = output
            export.outputFileType = .mp4
            await export.export()
            guard export.status == .completed else { throw export.error ?? RecordingFailure("Audio export failed.") }
        }
    }
}

struct ReplaySelection: Identifiable {
    let url: URL
    var id: URL { url }
}

struct MacReplayPreview: View {
    let url: URL
    var openDrawing: (Board) -> Void
    @Environment(\.dismiss) private var dismiss
    @State private var index: ReplayTimeline?
    @State private var player: AVPlayer?
    @State private var audio: AVAudioPlayer?
    @State private var image: NSImage?
    @State private var directory: URL?
    @State private var error: String?
    @State private var position = 0.0
    @State private var start: TimeInterval?
    @State private var currentFrame = -1
    private let ticker = Timer.publish(every: 0.1, on: .main, in: .common).autoconnect()

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(url.deletingPathExtension().lastPathComponent).font(.title3.bold())
            if let player {
                VideoPlayer(player: player).frame(minHeight: 360)
            } else if let index, let image {
                Image(nsImage: image).resizable().scaledToFit().frame(minHeight: 260)
                Slider(value: Binding(get: { position }, set: { value in
                    position = value
                    pause()
                    displayFrame()
                }), in: 0...Double(index.durationMs))
                .accessibilityLabel("Replay position")
                Button(start == nil ? "Play" : "Pause", action: toggle)
            } else if error == nil {
                ProgressView("Opening recording…").frame(minHeight: 240)
            }
            if let error { Text(error).foregroundStyle(.secondary) }
            HStack {
                if index != nil {
                    Button("Open editable drawing") { edit() }
                    if let directory, player != nil { Button("Save MP4…") { save(directory, name: ReplayTimeline.video) } }
                    if let directory, index?.hasAudio == true { Button("Save audio…") { save(directory, name: ReplayTimeline.audio) } }
                }
                Spacer()
                Button("Done") { dismiss() }
            }
        }
        .padding(20)
        .frame(minWidth: 630)
        .task { await load() }
        .onReceive(ticker) { _ in
            guard let start, let index else { return }
            position = min(Double(index.durationMs), (ProcessInfo.processInfo.systemUptime - start) * 1000)
            if let audio, !audio.isPlaying, position >= Double(index.audioOffsetMs), position / 1000 < audio.duration {
                audio.currentTime = (position - Double(index.audioOffsetMs)) / 1000
                audio.play()
            }
            displayFrame()
            if position >= Double(index.durationMs) { pause() }
        }
        .onDisappear {
            pause()
            player?.pause()
            player?.replaceCurrentItem(with: nil)
            if let directory { try? FileManager.default.removeItem(at: directory) }
        }
    }

    private func load() async {
        let temp = FileManager.default.temporaryDirectory.appendingPathComponent("Velin-replay-\(UUID().uuidString)", isDirectory: true)
        do {
            directory = temp
            let loaded = try await Task.detached(priority: .userInitiated) {
                let data = try MacReplayArchive.read(ReplayTimeline.metadata, from: url, maxBytes: 2 * 1024 * 1024)
                let timeline = try JSONDecoder().decode(ReplayTimeline.self, from: data)
                try timeline.validate()
                try FileManager.default.createDirectory(at: temp, withIntermediateDirectories: true)
                let video = temp.appendingPathComponent(ReplayTimeline.video)
                let audio = temp.appendingPathComponent(ReplayTimeline.audio)
                let hasVideo = (try? MacReplayArchive.extract(ReplayTimeline.video, from: url, to: video, maxBytes: 1536 * 1024 * 1024)) != nil
                if timeline.hasAudio {
                    try MacReplayArchive.extract(ReplayTimeline.audio, from: url, to: audio, maxBytes: 768 * 1024 * 1024)
                }
                return (timeline, hasVideo)
            }.value
            if Task.isCancelled {
                try? FileManager.default.removeItem(at: temp)
                return
            }
            index = loaded.0
            if loaded.1 {
                player = AVPlayer(url: temp.appendingPathComponent(ReplayTimeline.video))
            } else {
                if loaded.0.hasAudio { audio = try AVAudioPlayer(contentsOf: temp.appendingPathComponent(ReplayTimeline.audio)) }
                displayFrame()
            }
        } catch {
            self.error = error.localizedDescription
        }
    }

    private func edit() {
        do {
            let document = try MacReplayArchive.read(ReplayTimeline.board, from: url, maxBytes: BoardFile.maximumBytes)
            let board = try BoardFile.decode(document)
            dismiss()
            openDrawing(board)
        } catch { self.error = error.localizedDescription }
    }

    private func save(_ directory: URL, name: String) {
        let source = directory.appendingPathComponent(name)
        let panel = NSSavePanel()
        panel.nameFieldStringValue = url.deletingPathExtension().lastPathComponent + "." + source.pathExtension
        guard panel.runModal() == .OK, let destination = panel.url else { return }
        do {
            let staging = destination.deletingLastPathComponent().appendingPathComponent(".\(UUID().uuidString).tmp")
            defer { try? FileManager.default.removeItem(at: staging) }
            try FileManager.default.copyItem(at: source, to: staging)
            if FileManager.default.fileExists(atPath: destination.path) {
                _ = try FileManager.default.replaceItemAt(destination, withItemAt: staging)
            } else { try FileManager.default.moveItem(at: staging, to: destination) }
        } catch { self.error = error.localizedDescription }
    }

    private func toggle() {
        if start != nil { pause(); return }
        if let index, position >= Double(index.durationMs) { position = 0 }
        start = ProcessInfo.processInfo.systemUptime - position / 1000
        displayFrame()
    }

    private func pause() {
        start = nil
        audio?.pause()
    }

    private func displayFrame() {
        guard let index else { return }
        var low = 0, high = index.frameTimesMs.count
        while low + 1 < high {
            let next = (low + high) / 2
            if Double(index.frameTimesMs[next]) <= position { low = next }
            else { high = next }
        }
        guard low != currentFrame else { return }
        do {
            let data = try MacReplayArchive.read(ReplayTimeline.frame(low), from: url, maxBytes: 2048 * 1024)
            guard let source = CGImageSourceCreateWithData(data as CFData, nil),
                  let info = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any],
                  info[kCGImagePropertyPixelWidth] as? Int == index.width,
                  info[kCGImagePropertyPixelHeight] as? Int == index.height,
                  let frame = CGImageSourceCreateImageAtIndex(source, 0, nil) else {
                throw RecordingFailure("A replay frame could not be opened.")
            }
            image = NSImage(cgImage: frame, size: .zero)
            currentFrame = low
        } catch { pause(); self.error = error.localizedDescription }
    }
}
