import AppKit
import PDFKit

/// Stores the original document once. Page rectangles use top-left board coordinates.
final class PDFPaper: Codable, Equatable {
    let bytes: Data
    let document: CGPDFDocument
    let pageRects: [CGRect]
    let width: CGFloat
    let height: CGFloat
    static let maxBytes = 64 * 1024 * 1024
    static func == (lhs: PDFPaper, rhs: PDFPaper) -> Bool { lhs === rhs || lhs.bytes == rhs.bytes }

    init(_ bytes: Data) throws {
        guard bytes.count <= Self.maxBytes,
              let provider = CGDataProvider(data: bytes as CFData),
              let document = CGPDFDocument(provider) else {
            throw BoardFileError.invalid("choose a readable PDF up to 64 MB.")
        }
        guard document.isUnlocked && document.allowsCopying && document.allowsPrinting else {
            throw BoardFileError.invalid("use an unlocked PDF that permits copying and printing.")
        }
        guard (1...250).contains(document.numberOfPages) else {
            throw BoardFileError.invalid("choose a PDF with 1–250 pages.")
        }
        var sizes = [CGSize]()
        for number in 1...document.numberOfPages {
            guard let page = document.page(at: number) else { throw BoardFileError.invalid("a PDF page is missing.") }
            let box = page.getBoxRect(.cropBox).intersection(page.getBoxRect(.mediaBox))
            guard [box.width, box.height].allSatisfy({ $0.isFinite && (1...12_000).contains($0) }) && !box.isNull else {
                throw BoardFileError.invalid("the PDF has an unsupported page size.")
            }
            sizes.append(page.rotationAngle % 180 == 0 ? box.size : CGSize(width: box.height, height: box.width))
        }
        let width = (sizes.map(\.width).max() ?? 0) + 360
        var top: CGFloat = 0
        let rects = sizes.map { size in
            defer { top += size.height }
            return CGRect(x: (width - size.width) / 2, y: top, width: size.width, height: size.height)
        }
        guard top <= 950_000 else { throw BoardFileError.invalid("split this unusually tall PDF into smaller documents.") }
        self.bytes = bytes; self.document = document; self.pageRects = rects
        self.width = width; self.height = top
    }

    required convenience init(from decoder: Decoder) throws { try self.init(decoder.singleValueContainer().decode(Data.self)) }
    func encode(to encoder: Encoder) throws { var container = encoder.singleValueContainer(); try container.encode(bytes) }

    static func board(from url: URL) throws -> Board {
        let access = url.startAccessingSecurityScopedResource()
        defer { if access { url.stopAccessingSecurityScopedResource() } }
        let info = try url.resourceValues(forKeys: [.fileSizeKey, .isRegularFileKey])
        guard info.isRegularFile == true, let size = info.fileSize, size <= maxBytes else {
            throw BoardFileError.invalid("choose a local PDF up to 64 MB.")
        }
        let file = try FileHandle(forReadingFrom: url)
        defer { try? file.close() }
        let paper = try PDFPaper(try file.read(upToCount: maxBytes + 1) ?? Data())
        var board = Board(version: 2, title: url.deletingPathExtension().lastPathComponent, background: .plain,
                          width: paper.width, height: paper.height, pointsPerMM: 72 / 25.4)
        board.pdfPaper = paper
        return board
    }

    func pageIndex(at y: CGFloat) -> Int {
        pageRects.firstIndex(where: { y < $0.maxY }) ?? (pageRects.count - 1)
    }

    func sheet(_ index: Int) -> CGRect {
        CGRect(x: 0, y: pageRects[index].minY, width: width, height: pageRects[index].height)
    }

    func text(on index: Int) -> String {
        PDFDocument(data: bytes)?.page(at: index)?.string ?? ""
    }

    // AppKit canvas and PDF export use flipped coordinates. Quartz applies crop and rotation.
    func drawSource(_ index: Int, in rect: CGRect, context: CGContext) {
        guard let page = document.page(at: index + 1) else { return }
        context.saveGState()
        context.clip(to: rect)
        context.setFillColor(CGColor(gray: 1, alpha: 1)); context.fill(rect)
        context.translateBy(x: rect.minX, y: rect.maxY)
        context.scaleBy(x: 1, y: -1)
        context.concatenate(page.getDrawingTransform(.cropBox, rect: CGRect(origin: .zero, size: rect.size),
                                                      rotate: 0, preserveAspectRatio: true))
        context.drawPDFPage(page)
        context.restoreGState()
    }

    private let previews: NSCache<NSString, CGImage> = {
        let cache = NSCache<NSString, CGImage>()
        cache.totalCostLimit = 36 * 1024 * 1024; cache.countLimit = 12
        return cache
    }()

    @MainActor private func preview(_ index: Int, rect: CGRect, density: CGFloat) -> CGImage? {
        let longest = max(rect.width, rect.height)
        let requested = max(1, min(3072, longest * density))
        let edge = min(3072, max(256, Int(pow(2, ceil(log2(requested))))))
        let key = "\(index)-\(edge)" as NSString
        if let image = previews.object(forKey: key) { return image }
        let scale = CGFloat(edge) / longest
        let w = max(1, Int(ceil(rect.width * scale))), h = max(1, Int(ceil(rect.height * scale)))
        guard let bitmap = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8,
                                     bytesPerRow: 4 * w, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                     bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { return nil }
        bitmap.translateBy(x: 0, y: CGFloat(h)); bitmap.scaleBy(x: CGFloat(w)/rect.width, y: -CGFloat(h)/rect.height)
        drawSource(index, in: CGRect(origin: .zero, size: rect.size), context: bitmap)
        guard let image = bitmap.makeImage() else { return nil }
        previews.setObject(image, forKey: key, cost: image.bytesPerRow * image.height)
        return image
    }

    @MainActor func draw(in visible: CGRect, context: CGContext, previewDensity: CGFloat? = nil) {
        for (index, rect) in pageRects.enumerated() where sheet(index).intersects(visible) {
            context.saveGState()
            let row = sheet(index)
            context.clip(to: row)
            context.setFillColor(CGColor(srgbRed: 0.965, green: 0.975, blue: 0.995, alpha: 1)); context.fill(row)
            context.setStrokeColor(CGColor(srgbRed: 0.77, green: 0.82, blue: 0.90, alpha: 1)); context.setLineWidth(0.5)
            let first = rect.minY + max(1, ceil((visible.minY - rect.minY) / 24)) * 24
            for y in stride(from: first, to: min(visible.maxY, rect.maxY), by: 24) {
                for span in [12...max(12, rect.minX - 12), (rect.maxX + 12)...max(rect.maxX + 12, width - 12)] {
                    context.move(to: CGPoint(x: span.lowerBound, y: y)); context.addLine(to: CGPoint(x: span.upperBound, y: y))
                }
            }
            context.strokePath()
            if rect.intersects(visible) {
                if let density = previewDensity, let image = preview(index, rect: rect, density: density) {
                    context.saveGState()
                    context.translateBy(x: rect.minX, y: rect.maxY); context.scaleBy(x: 1, y: -1)
                    context.interpolationQuality = .high; context.draw(image, in: CGRect(origin: .zero, size: rect.size))
                    context.restoreGState()
                } else { drawSource(index, in: rect, context: context) }
            }
            context.stroke(row, width: 0.7); context.stroke(rect, width: 0.5)
            context.restoreGState()
        }
    }
}
