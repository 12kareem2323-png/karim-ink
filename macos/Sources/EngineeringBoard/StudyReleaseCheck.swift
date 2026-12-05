import AppKit
import PDFKit

@MainActor
enum StudyReleaseCheck {
    static func run(in output: URL) throws -> Board {
        func require(_ condition: Bool, _ explanation: String) throws {
            if !condition { throw BoardFileError.invalid("release check: " + explanation) }
        }
        // Two real, selectable PDF pages with an asymmetric marker and a cropped, rotated second page.
        let doc = PDFDocument()
        for (i, title) in ["Beam deflection", "Load and span"].enumerated() {
            var fixture = Board(background: .plain, width: 410, height: 502, pointsPerMM: 72 / 25.4)
            fixture.elements = [
                DrawingElement(kind: .text, points: [.init(x: 32,y: 46)], text: title, fontSize: 26),
                DrawingElement(kind: .text, points: [.init(x: 32,y: 93)], text: "Applied force = 120 N", fontSize: 16),
                DrawingElement(kind: .rectangle, points: [.init(x: 24,y: 16), .init(x: 46,y: 30)], color: .red, fill: true)]
            if i == 0 {
                fixture.elements += [
                    DrawingElement(kind: .line, points: [.init(x: 48,y: 247),.init(x: 356,y: 247)], color: .graphite, width: 5),
                    DrawingElement(kind: .arrow, points: [.init(x: 202,y: 148),.init(x: 202,y: 239)], color: .teal, width: 3),
                    DrawingElement(kind: .triangle, points: [.init(x: 58,y: 250),.init(x: 45,y: 270),.init(x: 71,y: 270)], color: .graphite, width: 2),
                    DrawingElement(kind: .triangle, points: [.init(x: 346,y: 250),.init(x: 333,y: 270),.init(x: 359,y: 270)], color: .graphite, width: 2),
                    DrawingElement(kind: .text, points: [.init(x: 219,y: 170)], color: .teal, text: "120 N", fontSize: 16),
                    DrawingElement(kind: .text, points: [.init(x: 46,y: 310)], text: "Find the support reactions.", fontSize: 15)
                ]
            }
            let data = try BoardExport.data(board: fixture, format: .pdf)
            guard let page = PDFDocument(data: data)?.page(at: 0) else { throw BoardExportError.encodingFailed }
            if i == 1 { page.setBounds(CGRect(x: 8, y: 12, width: 380, height: 468), for: .cropBox); page.rotation = 90 }
            doc.insert(page, at: i)
        }
        let url = output.appendingPathComponent("source.pdf")
        guard doc.write(to: url) else { throw BoardExportError.encodingFailed }
        let original = try Data(contentsOf: url)
        let store = BoardStore(directory: output.appendingPathComponent("StudyTestLibrary"))
        var board = try store.importBoard(from: url)
        guard let paper = board.pdfPaper else { throw BoardExportError.encodingFailed }
        try require(paper.pageRects.count == 2 && paper.pageRects[1].size == CGSize(width: 468, height: 380), "crop or rotation")
        try require(paper.pageRects[0].minX >= 180 && board.width - paper.pageRects[0].maxX >= 180, "ruled margins")
        for (i, rect) in paper.pageRects.enumerated() {
            board.elements.append(DrawingElement(kind: .text, points: [.init(x: 16,y: rect.minY + 72)], text: "Left note " + String(i+1), fontSize: 13))
            board.elements.append(DrawingElement(kind: .text, points: [.init(x: rect.maxX + 16,y: rect.minY + 72)], text: "Right note " + String(i+1), fontSize: 13))
        }
        let saved = try BoardFile.decode(BoardFile.encode(board))
        try require(saved == board && saved.pdfPaper?.bytes == original, "editable round trip")
        let exported = try BoardExport.data(board: saved, format: .pdf)
        try exported.write(to: output.appendingPathComponent("Annotated example.pdf"))
        guard let reopened = PDFDocument(data: exported), reopened.pageCount == 2 else { throw BoardExportError.encodingFailed }
        for i in 0..<2 {
            let pageText = reopened.page(at: i)?.string ?? ""
            let originalTitle = i == 0 ? "Beam deflection" : "Load and span"
            try require(pageText.contains(originalTitle) && pageText.contains("Left note " + String(i+1)) && pageText.contains("Right note " + String(i+1)), "source or margin text lost on page " + String(i+1))
            let other = i == 0 ? "Left note 2" : "Left note 1"
            try require(!pageText.contains(other), "ink leaked across pages")
        }
        let png = try BoardExport.data(board: saved, format: .png, pageIndex: 0)
        try png.write(to: output.appendingPathComponent("Annotated page.png"))
        let jpeg = try BoardExport.data(board: saved, format: .jpeg, pageIndex: 1)
        try require(try SafeImage.validate(jpeg).height == 760, "current-page JPEG size")
        guard let bitmap = NSBitmapImageRep(data: png) else { throw BoardExportError.encodingFailed }
        let marker = bitmap.colorAt(x: Int((paper.pageRects[0].minX + 24)*2), y: 46)?.usingColorSpace(.sRGB)
        try require((marker?.redComponent ?? 0) > 0.65 && (marker?.greenComponent ?? 1) < 0.5, "marker moved or image inverted")
        let imageURL = output.appendingPathComponent("Annotated page.png")
        let imageBoard = try store.importBoard(from: imageURL)
        try require(imageBoard.elements.first?.imageData == png, "image bytes changed during import")
        let session = DrawingSession(board: Board(), storesPreferences: false)
        try session.insertImage(jpeg, at: CGPoint(x: 50, y: 80))
        try require(session.board.elements.first?.imageData == jpeg && session.selectedIDs.isEmpty, "image insertion")
        session.undo(); try require(session.board.elements.isEmpty, "image undo")
        try require(try Data(contentsOf: url) == original, "source changed")
        let circle = (0...96).map { i -> InkPoint in
            let t = Double(i) * .pi / 48
            return InkPoint(x: cos(t)*85 + 120, y: sin(t)*60 + 100)
        }
        let samples = HeldShapeModel.samples(circle)
        let length = zip(samples,samples.dropFirst()).reduce(0.0) { $0 + hypot($1.0.x-$1.1.x, $1.0.y-$1.1.y) }
        try require(HeldShapeModel.closedFit(samples,length: length)?.kind == .ellipse, "ellipse fit")
        let corners = [CGPoint(x: 0,y: 0), CGPoint(x: 100,y: 0), CGPoint(x: 100,y: 50), CGPoint(x: 0,y: 50), .zero]
        let rectSamples = HeldShapeModel.samples(corners.map { p in InkPoint(x: p.x*cos(0.4)-p.y*sin(0.4), y: p.x*sin(0.4)+p.y*cos(0.4)) })
        try require(HeldShapeModel.closedFit(rectSamples,length: 300)?.kind == .rectangle, "rotated rectangle fit")
        try require(HeldShapeModel.closedFit(rectSamples,length: 600) == nil, "double loop accepted")
        return saved
    }
}
