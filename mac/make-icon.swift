// Draws the 1024px app icon: the same "M↓" mark as the page, black on a white tile.
import AppKit

let out = CommandLine.arguments[1]
let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 1024, pixelsHigh: 1024, bitsPerSample: 8, samplesPerPixel: 4,
                           hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)

let tile = NSBezierPath(roundedRect: NSRect(x: 100, y: 100, width: 824, height: 824), xRadius: 185, yRadius: 185)
let shadow = NSShadow()
shadow.shadowBlurRadius = 28
shadow.shadowOffset = NSSize(width: 0, height: -14)
shadow.shadowColor = NSColor(white: 0, alpha: 0.25)
shadow.set()
NSColor.white.setFill()
tile.fill()
NSShadow().set()
NSGradient(starting: NSColor.white, ending: NSColor(white: 0.93, alpha: 1))!.draw(in: tile, angle: -90)

// Glyph from the page logo (26-unit SVG box), centred on (13,13).
let u = 38.0
func pt(_ x: Double, _ y: Double) -> NSPoint { NSPoint(x: 512 + (x - 13) * u, y: 512 - (y - 13) * u) }
let glyph = NSBezierPath()
glyph.move(to: pt(6, 17)); glyph.line(to: pt(6, 9)); glyph.line(to: pt(9.5, 13)); glyph.line(to: pt(13, 9)); glyph.line(to: pt(13, 17))
glyph.move(to: pt(17, 9)); glyph.line(to: pt(17, 17))
glyph.move(to: pt(14, 14)); glyph.line(to: pt(17, 17)); glyph.line(to: pt(20, 14))
glyph.lineWidth = 64
glyph.lineCapStyle = .round
glyph.lineJoinStyle = .round
NSColor(white: 0.07, alpha: 1).setStroke()
glyph.stroke()

NSGraphicsContext.current = nil
try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: out))
