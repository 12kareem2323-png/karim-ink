import CoreGraphics
import Foundation

/// On-device template classifier. Each outline contributes equally spaced samples,
/// so a pause or a high-report-rate pen cannot disproportionately weight a corner.
enum HeldShapeModel {
    static func samples(_ input: [InkPoint], limit: Int = 64) -> [CGPoint] {
        guard let first = input.first, let last = input.last, input.count > 1 else { return input.map(\.cg) }
        var length: CGFloat = 0
        for i in 1..<input.count { length += hypot(input[i].x - input[i-1].x, input[i].y - input[i-1].y) }
        guard length > 0 else { return [first.cg] }
        let step = length / CGFloat(limit - 1)
        var next = step, along: CGFloat = 0, result = [first.cg]
        for i in 1..<input.count {
            let a = input[i-1], b = input[i], dx = b.x-a.x, dy = b.y-a.y
            let distance = hypot(dx, dy)
            guard distance > 0 else { continue }
            while next <= along + distance && result.count < limit - 1 {
                let t = (next - along) / distance
                result.append(CGPoint(x: a.x + dx * t, y: a.y + dy * t))
                next += step
            }
            along += distance
        }
        result.append(last.cg)
        return result
    }

    struct Fit {
        let kind: DrawingElement.Kind
        let rect: CGRect
        let angle: CGFloat
    }

    /// Fit a minimum-area frame, then score the normalised trace against the two outlines.
    /// Opposite sides must be visited and the travelled perimeter must agree with one loop.
    static func closedFit(_ points: [CGPoint], length: CGFloat) -> Fit? {
        guard points.count > 7 else { return nil }
        var best: (angle: CGFloat, rect: CGRect, area: CGFloat)?
        for i in points.indices.dropFirst() {
            let a = points[i-1], b = points[i], angle = atan2(b.y-a.y, b.x-a.x)
            let c = cos(angle), s = sin(angle)
            guard abs(b.x-a.x) + abs(b.y-a.y) > 0.01 else { continue }
            var loX = CGFloat.infinity, loY = CGFloat.infinity, hiX = -CGFloat.infinity, hiY = -CGFloat.infinity
            for p in points {
                let x = p.x*c+p.y*s, y = -p.x*s+p.y*c
                loX = min(loX,x); hiX = max(hiX,x); loY = min(loY,y); hiY = max(hiY,y)
            }
            let rect = CGRect(x: loX, y: loY, width: hiX-loX, height: hiY-loY)
            let area = rect.width * rect.height
            if best == nil || area < best!.area { best = (angle, rect, area) }
        }
        guard let best, min(best.rect.width, best.rect.height) > 0 else { return nil }
        let box = best.rect, angle = best.angle, c = cos(angle), s = sin(angle)
        var roundScore: CGFloat = 0, squareScore: CGFloat = 0, cornerMask = 0
        for p in points {
            let x = 2*(p.x*c+p.y*s-box.midX)/box.width, y = 2*(-p.x*s+p.y*c-box.midY)/box.height
            roundScore += abs(hypot(x,y)-1)
            squareScore += min(abs(abs(x)-1), abs(abs(y)-1))
            if min(abs(x),abs(y)) > 0.72 { cornerMask |= 1 << ((x >= 0 ? 1 : 0) + (y >= 0 ? 2 : 0)) }
        }
        let count = CGFloat(points.count)
        let kind: DrawingElement.Kind
        let perimeter: CGFloat
        if squareScore/count < 0.09 && squareScore < roundScore && cornerMask == 15 {
            kind = .rectangle; perimeter = 2*(box.width+box.height)
        } else if roundScore/count < 0.09 && roundScore < squareScore {
            kind = .ellipse
            let a = box.width/2, b = box.height/2
            perimeter = .pi * (3*(a+b) - sqrt((3*a+b)*(a+3*b)))
        } else { return nil }
        guard (0.83...1.16).contains(length/perimeter) else { return nil }
        let cx = box.midX*c-box.midY*s, cy = box.midX*s+box.midY*c
        return Fit(kind: kind, rect: CGRect(x: cx-box.width/2, y: cy-box.height/2, width: box.width, height: box.height),
                   angle: angle * 180 / .pi)
    }
}
