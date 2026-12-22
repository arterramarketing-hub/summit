// Renders the power-up artwork: the Gnarberry soda can's label and lid.
// Run: swift Tools/MakeCans.swift Assets/Summit/Resources/PowerUps
//
// Gnarberry is Vertigo's own made-up wild-berry soda, drawn here from scratch (no real brand's name, logo, wordmark,
// lettering, layout or colour scheme). A deep violet body glowing brighter at its heart, with fizz rising through it;
// sunny yellow bands with scalloped, dripping edges; its own lettering: GNAR over BERRY in round, upright bubble
// capitals (no slant, no extrusion), sunny yellow with a white keyline and a fat ink-violet outline, GNAR bowed up
// in an arch; and its mascot, a grinning blackberry in ski goggles with two teal leaves on top. Then the can's
// sweat: condensation beads and a few runs. Big round shapes and hard contrast, so it reads as "the purple can"
// from far up the slope.
import AppKit
import CoreText

let out = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "."

func font(_ size: CGFloat) -> NSFont {
    return NSFont(name: "ArialRoundedMTBold", size: size) ?? NSFont(name: "AvenirNext-Heavy", size: size) ?? NSFont.boldSystemFont(ofSize: size)
}

// (fully opaque art, so the default premultiplied format is fine: AppKit cannot draw into a
// non-premultiplied bitmap, that format is only for writing raw pixels)
func canvas(_ w: Int, _ h: Int, _ draw: (CGFloat, CGFloat) -> Void) -> NSBitmapImageRep {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4,
                               hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    draw(CGFloat(w), CGFloat(h))
    NSGraphicsContext.restoreGraphicsState()
    return rep
}

func save(_ rep: NSBitmapImageRep, _ name: String) {
    try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "\(out)/\(name).png"))
}

func rgb(_ r: CGFloat, _ g: CGFloat, _ b: CGFloat, _ a: CGFloat = 1) -> NSColor { NSColor(calibratedRed: r, green: g, blue: b, alpha: a) }
let deep = rgb(0.22, 0.05, 0.44)     // the body toward the bands: deep violet
let violet = rgb(0.40, 0.12, 0.68)   // the body
let glowC = rgb(0.62, 0.30, 0.92)    // its bright heart
let ink = rgb(0.12, 0.02, 0.25)      // outlines, the band lettering
let sun = rgb(1.00, 0.85, 0.14)      // the bands and the letters' face
let amber = rgb(1.00, 0.62, 0.12)    // the face's warm foot
let berry = rgb(0.90, 0.18, 0.55)    // the mascot
let berryLo = rgb(0.55, 0.06, 0.35)
let leaf = rgb(0.10, 0.78, 0.68)     // teal
let white = rgb(1.00, 0.99, 0.97)

var ctx: CGContext { NSGraphicsContext.current!.cgContext }

/// A word as one path of glyph outlines (CoreText), upright, centred on the origin, scaled to sit within `fit`
/// wide. With `arch` > 0 the letters stand round a circle of that radius, so the word bows up in the middle.
func wordPath(_ s: String, size: CGFloat, track: CGFloat, arch: CGFloat, fit: CGFloat) -> CGPath {
    let f = font(size) as CTFont
    var chars = Array(s.utf16), glyphs = [CGGlyph](repeating: 0, count: chars.count)
    CTFontGetGlyphsForCharacters(f, &chars, &glyphs, chars.count)
    var adv = [CGSize](repeating: .zero, count: glyphs.count)
    CTFontGetAdvancesForGlyphs(f, .horizontal, glyphs, &adv, glyphs.count)
    var total: CGFloat = 0
    for a in adv { total += a.width + size * track }
    total -= size * track
    let path = CGMutablePath()
    var x: CGFloat = -total / 2
    for (i, g) in glyphs.enumerated() {
        let mid = x + adv[i].width / 2
        if let gp = CTFontCreatePathForGlyph(f, g, nil) {
            var t: CGAffineTransform
            if arch > 0 {
                let th = mid / arch
                t = CGAffineTransform(translationX: arch * sin(th), y: arch * cos(th) - arch)
                    .rotated(by: -th).translatedBy(x: -adv[i].width / 2, y: 0)
            } else {
                t = CGAffineTransform(translationX: x, y: 0)
            }
            path.addPath(gp, transform: t)
        }
        x += adv[i].width + size * track
    }
    let b = path.boundingBoxOfPath
    let k = min(1, fit / b.width)
    var sc = CGAffineTransform(scaleX: k, y: k).translatedBy(x: -b.midX, y: -b.midY)
    return path.copy(using: &sc)!
}

/// Bubble lettering: a fat ink outline, a white keyline inside it, a sunny face warming to amber at its foot,
/// and a soft white shine across the top of each letter.
func letters(_ p: CGPath, at c: CGPoint, outline: CGFloat) {
    let c0 = ctx
    c0.saveGState()
    c0.translateBy(x: c.x, y: c.y)
    c0.setLineJoin(.round); c0.setLineCap(.round)
    c0.addPath(p); c0.setStrokeColor(ink.cgColor); c0.setLineWidth(outline * 2.6); c0.strokePath()
    c0.addPath(p); c0.setStrokeColor(white.cgColor); c0.setLineWidth(outline * 1.1); c0.strokePath()
    c0.saveGState()
    c0.addPath(p); c0.clip()
    let b = p.boundingBoxOfPath
    let grad = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: [amber.cgColor, sun.cgColor, sun.cgColor] as CFArray, locations: [0, 0.5, 1])!
    c0.drawLinearGradient(grad, start: CGPoint(x: 0, y: b.minY), end: CGPoint(x: 0, y: b.maxY), options: [])
    c0.setFillColor(rgb(1, 1, 1, 0.35).cgColor)
    c0.fillEllipse(in: CGRect(x: b.minX - b.width * 0.1, y: b.minY + b.height * 0.62, width: b.width * 1.2, height: b.height * 0.7))
    c0.restoreGState()
    c0.restoreGState()
}

/// A band with a scalloped edge facing the body (`up`: the bottom band, its bumps pointing up).
func band(_ W: CGFloat, y0: CGFloat, y1: CGFloat, up: Bool, bump: CGFloat) {
    sun.setFill()
    NSRect(x: 0, y: y0, width: W, height: y1 - y0).fill()
    let edge = up ? y1 : y0
    let n = Int(W / (bump * 2))
    let step = W / CGFloat(n)
    for i in 0..<n {
        let cx = step * (CGFloat(i) + 0.5)
        // every third bump runs on as a drip
        let drip = i % 3 == 1 ? bump * 1.6 : 0
        let r = NSRect(x: cx - step / 2, y: edge - bump, width: step, height: bump * 2)
        NSBezierPath(ovalIn: r).fill()
        if drip > 0 {
            let dy: CGFloat = up ? 1 : -1
            let d = NSBezierPath(roundedRect: NSRect(x: cx - step * 0.16, y: up ? edge : edge - bump - drip, width: step * 0.32, height: bump + drip),
                                 xRadius: step * 0.16, yRadius: step * 0.16)
            d.fill()
            _ = dy
        }
    }
}

/// The mascot: a grinning blackberry (a cluster of round drupelets) in ski goggles, two teal leaves on top.
func mascot(cx: CGFloat, cy: CGFloat, r: CGFloat) {
    let c0 = ctx
    // leaves first, behind the berry
    for s: CGFloat in [-1, 1] {
        c0.saveGState()
        c0.translateBy(x: cx + s * r * 0.22, y: cy + r * 0.92)
        c0.rotate(by: -s * 0.6)
        let l = CGRect(x: -r * 0.17, y: 0, width: r * 0.34, height: r * 0.62)
        c0.setFillColor(ink.cgColor); c0.fillEllipse(in: l.insetBy(dx: -r * 0.05, dy: -r * 0.05))
        c0.setFillColor(leaf.cgColor); c0.fillEllipse(in: l)
        c0.setStrokeColor(rgb(0.05, 0.45, 0.42).cgColor); c0.setLineWidth(r * 0.03)
        c0.move(to: CGPoint(x: 0, y: r * 0.05)); c0.addLine(to: CGPoint(x: 0, y: r * 0.55)); c0.strokePath()
        c0.restoreGState()
    }
    // the drupelets, on a rough grid inside the berry's round, back row first
    var bumps: [CGPoint] = []
    let d = r * 0.36
    var y = -r
    var row = 0
    while y <= r {
        let half = sqrt(max(0, r * r - y * y))
        var x = -half + (row % 2 == 0 ? 0 : d / 2)
        while x <= half { bumps.append(CGPoint(x: cx + x, y: cy + y)); x += d }
        y += d * 0.86; row += 1
    }
    c0.setFillColor(ink.cgColor)
    c0.fillEllipse(in: CGRect(x: cx - r * 1.12, y: cy - r * 1.1, width: r * 2.24, height: r * 2.22))
    for p in bumps {
        let q = CGRect(x: p.x - d * 0.62, y: p.y - d * 0.62, width: d * 1.24, height: d * 1.24)
        c0.setFillColor(berryLo.cgColor); c0.fillEllipse(in: q)
        c0.setFillColor(berry.cgColor); c0.fillEllipse(in: q.insetBy(dx: d * 0.08, dy: d * 0.08).offsetBy(dx: -d * 0.04, dy: d * 0.05))
        c0.setFillColor(rgb(1, 0.85, 0.95, 0.9).cgColor); c0.fillEllipse(in: CGRect(x: p.x - d * 0.32, y: p.y + d * 0.1, width: d * 0.24, height: d * 0.2))
    }
    // the goggles' strap across the berry, then the frame and a mirrored lens
    c0.setFillColor(ink.cgColor)
    c0.fill(CGRect(x: cx - r * 1.08, y: cy + r * 0.12, width: r * 2.16, height: r * 0.26))
    let frame = CGPath(roundedRect: CGRect(x: cx - r * 0.82, y: cy - r * 0.08, width: r * 1.64, height: r * 0.68), cornerWidth: r * 0.3, cornerHeight: r * 0.3, transform: nil)
    c0.addPath(frame); c0.setStrokeColor(ink.cgColor); c0.setLineWidth(r * 0.16); c0.strokePath()
    c0.addPath(frame); c0.setFillColor(white.cgColor); c0.fillPath()
    let lens = CGPath(roundedRect: CGRect(x: cx - r * 0.7, y: cy + r * 0.02, width: r * 1.4, height: r * 0.48), cornerWidth: r * 0.22, cornerHeight: r * 0.22, transform: nil)
    c0.saveGState(); c0.addPath(lens); c0.clip()
    let lg = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: [rgb(0.10, 0.85, 0.95).cgColor, rgb(0.35, 0.45, 1.0).cgColor, rgb(1.0, 0.40, 0.75).cgColor] as CFArray, locations: [0, 0.5, 1])!
    c0.drawLinearGradient(lg, start: CGPoint(x: cx - r * 0.7, y: cy + r * 0.5), end: CGPoint(x: cx + r * 0.7, y: cy), options: [])
    c0.setFillColor(rgb(1, 1, 1, 0.55).cgColor)
    c0.move(to: CGPoint(x: cx - r * 0.45, y: cy + r * 0.5)); c0.addLine(to: CGPoint(x: cx - r * 0.25, y: cy + r * 0.5))
    c0.addLine(to: CGPoint(x: cx - r * 0.55, y: cy)); c0.addLine(to: CGPoint(x: cx - r * 0.75, y: cy)); c0.closePath(); c0.fillPath()
    c0.restoreGState()
    c0.addPath(lens); c0.setStrokeColor(ink.cgColor); c0.setLineWidth(r * 0.05); c0.strokePath()
    // the grin
    c0.setLineCap(.round)
    c0.addArc(center: CGPoint(x: cx, y: cy - r * 0.32), radius: r * 0.34, startAngle: .pi * 1.15, endAngle: .pi * 1.85, clockwise: false)
    c0.setStrokeColor(ink.cgColor); c0.setLineWidth(r * 0.12); c0.strokePath()
}

/// Fizz: rings of bubbles rising through the body, smallest at the foot.
func fizz(_ W: CGFloat, _ H: CGFloat) {
    srand48(5)
    let c0 = ctx
    for _ in 0..<170 {
        let x = CGFloat(drand48()) * W, y = H * CGFloat(0.1 + drand48() * 0.8)
        let r = CGFloat(4 + 22 * pow(Double(y / H), 1.5) * drand48())
        c0.setStrokeColor(rgb(0.85, 0.72, 1.0, 0.45).cgColor); c0.setLineWidth(max(1.5, r * 0.22))
        c0.strokeEllipse(in: CGRect(x: x - r, y: y - r, width: r * 2, height: r * 2))
        c0.setFillColor(rgb(1, 1, 1, 0.4).cgColor)
        c0.fillEllipse(in: CGRect(x: x - r * 0.5, y: y + r * 0.15, width: r * 0.4, height: r * 0.35))
    }
}

/// Condensation: beads of water all over the can (a dark bottom edge, a bright top-left glint), and a few runs.
func sweat(_ W: CGFloat, _ H: CGFloat) {
    srand48(11)
    func bead(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat) {
        let o = NSBezierPath(ovalIn: NSRect(x: x - r, y: y - r * 1.08, width: r * 2, height: r * 2.16))
        rgb(0.08, 0.0, 0.18, 0.16).setFill(); o.fill()
        let lo = NSBezierPath(ovalIn: NSRect(x: x - r * 0.8, y: y - r * 1.0, width: r * 1.6, height: r * 0.9))
        rgb(1, 1, 1, 0.22).setFill(); lo.fill()
        let g = NSBezierPath(ovalIn: NSRect(x: x - r * 0.55, y: y + r * 0.25, width: r * 0.55, height: r * 0.5))
        rgb(1, 1, 1, 0.85).setFill(); g.fill()
        o.lineWidth = max(1, r * 0.12); rgb(0.08, 0.0, 0.15, 0.25).setStroke(); o.stroke()
    }
    for _ in 0..<420 {
        let r = CGFloat(2.5 + pow(drand48(), 2.2) * 13)
        bead(CGFloat(drand48()) * W, CGFloat(drand48()) * H, r)
    }
    // runs: a drop that slid down, leaving a wet track
    for _ in 0..<9 {
        let x = CGFloat(drand48()) * W, y0 = H * CGFloat(0.5 + drand48() * 0.4), len = H * CGFloat(0.15 + drand48() * 0.3)
        let w = CGFloat(4 + drand48() * 4)
        let track = NSBezierPath()
        track.move(to: NSPoint(x: x, y: y0))
        var yy = y0, xx = x
        while yy > y0 - len { yy -= 12; xx += CGFloat(drand48() - 0.5) * 3; track.line(to: NSPoint(x: xx, y: yy)) }
        track.lineWidth = w; track.lineCapStyle = .round
        rgb(1, 1, 1, 0.16).setStroke(); track.stroke()
        track.lineWidth = w * 0.3; rgb(1, 1, 1, 0.35).setStroke(); track.stroke()
        bead(xx, yy, w * 1.5)
    }
}

// ---- the label: wraps once round the can, carrying the design twice so it reads from any side.
// Its shape matches the can's side (a turn of a 0.27 m can is 1.7 m round and 0.95 m tall), so each half is a
// little taller than it is wide and the name stacks: an arched GNAR over BERRY, the mascot under them.
let label = canvas(2048, 1144) { W, H in
    // the violet body, glowing brighter at its heart
    NSGradient(colors: [deep, violet, glowC, violet, deep], atLocations: [0, 0.25, 0.58, 0.85, 1], colorSpace: .deviceRGB)!
        .draw(in: NSRect(x: 0, y: 0, width: W, height: H), angle: 90)
    for k in 0..<2 {
        let cx = W * (0.25 + 0.5 * CGFloat(k))
        let rad = NSGradient(colors: [rgb(0.78, 0.50, 1.0, 0.6), rgb(0.62, 0.30, 0.92, 0)])!
        rad.draw(fromCenter: NSPoint(x: cx, y: H * 0.6), radius: 0, toCenter: NSPoint(x: cx, y: H * 0.6), radius: W * 0.24, options: [])
    }
    fizz(W, H)
    // the bands: sunny yellow, scalloped and dripping into the body
    band(W, y0: 0, y1: H * 0.07, up: true, bump: H * 0.022)
    band(W, y0: H * 0.91, y1: H, up: false, bump: H * 0.022)
    let small: [NSAttributedString.Key: Any] = [.font: font(H * 0.048), .foregroundColor: ink, .kern: H * 0.008]
    func centred(_ s: String, _ x: CGFloat, _ y: CGFloat) {
        let a = NSAttributedString(string: s, attributes: small)
        a.draw(at: NSPoint(x: x - a.size().width / 2, y: y))
    }
    for k in 0..<2 {
        let cx = W * (0.25 + 0.5 * CGFloat(k))
        centred("WILD BERRY  \u{2022}  FIZZ", cx, H * 0.928)
        centred("SIP  \u{2022}  SEND  \u{2022}  REPEAT", cx, H * 0.008)
        // the mascot, then the name over it
        mascot(cx: cx, cy: H * 0.255, r: H * 0.105)
        letters(wordPath("GNAR", size: H * 0.3, track: 0.02, arch: H * 0.9, fit: W * 0.36), at: CGPoint(x: cx, y: H * 0.745), outline: H * 0.016)
        letters(wordPath("BERRY", size: H * 0.19, track: 0.04, arch: 0, fit: W * 0.38), at: CGPoint(x: cx, y: H * 0.54), outline: H * 0.014)
    }
    // the can sweating in the sun
    sweat(W, H)
}
save(label, "GnarberryLabel")

// ---- the lid: brushed aluminium, a rolled rim and the tab's rivet and mouth (the tab itself is a part, PowerUps.cs)
let lid = canvas(256, 256) { W, H in
    let c = NSPoint(x: W / 2, y: H / 2)
    NSColor(calibratedWhite: 0.62, alpha: 1).setFill(); NSRect(x: 0, y: 0, width: W, height: H).fill()
    srand48(3)
    for r in stride(from: CGFloat(2), to: W / 2, by: 2) {
        let g = 0.70 + 0.12 * CGFloat(drand48())
        let p = NSBezierPath(ovalIn: NSRect(x: c.x - r, y: c.y - r, width: r * 2, height: r * 2))
        p.lineWidth = 1.2; NSColor(calibratedWhite: g, alpha: 1).setStroke(); p.stroke()
    }
    let rim = NSBezierPath(ovalIn: NSRect(x: c.x - W * 0.47, y: c.y - H * 0.47, width: W * 0.94, height: H * 0.94))
    rim.lineWidth = W * 0.05; NSColor(calibratedWhite: 0.9, alpha: 1).setStroke(); rim.stroke()
    let rim2 = NSBezierPath(ovalIn: NSRect(x: c.x - W * 0.43, y: c.y - H * 0.43, width: W * 0.86, height: H * 0.86))
    rim2.lineWidth = 2; NSColor(calibratedWhite: 0.45, alpha: 1).setStroke(); rim2.stroke()
    let rivet = NSBezierPath(ovalIn: NSRect(x: c.x - W * 0.035, y: c.y - H * 0.035, width: W * 0.07, height: H * 0.07))
    NSColor(calibratedWhite: 0.55, alpha: 1).setFill(); rivet.fill()
    let mouth = NSBezierPath(roundedRect: NSRect(x: c.x - W * 0.14, y: c.y - H * 0.34, width: W * 0.28, height: H * 0.2), xRadius: W * 0.08, yRadius: W * 0.08)
    mouth.lineWidth = 3; NSColor(calibratedWhite: 0.5, alpha: 1).setStroke(); mouth.stroke()
}
save(lid, "CanLid")
print("cans written to \(out)")
