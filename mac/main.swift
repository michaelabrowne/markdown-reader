// Markdown Reader: a document-based Mac app that renders markdown with the page in web/index.html.
// Each window (or tab) is one file. Edits autosave to the file, like TextEdit.
import Cocoa
import WebKit
import UniformTypeIdentifiers

let markdownExtensions: Set<String> = ["md", "markdown", "mdown", "mkd", "mkdn"]
let markdownType = "net.daringfireball.markdown"

// Serves the bundled page from mdr://app/… and local files (images, linked docs) from mdr://file/<absolute path>.
final class SchemeHandler: NSObject, WKURLSchemeHandler {
    let webRoot: URL
    init(webRoot: URL) { self.webRoot = webRoot.standardizedFileURL }

    static let mimeTypes = ["html": "text/html", "js": "text/javascript", "css": "text/css", "woff2": "font/woff2",
                            "svg": "image/svg+xml", "png": "image/png", "jpg": "image/jpeg", "jpeg": "image/jpeg",
                            "gif": "image/gif", "webp": "image/webp"]

    func webView(_ webView: WKWebView, start task: WKURLSchemeTask) {
        guard let url = task.request.url else { return }
        var file: URL?
        if url.host == "app" {
            let f = webRoot.appendingPathComponent(url.path).standardizedFileURL
            if f.path.hasPrefix(webRoot.path + "/") { file = f }
        } else if url.host == "file" {
            file = URL(fileURLWithPath: url.path)
        }
        guard let file, let data = try? Data(contentsOf: file) else {
            task.didFailWithError(URLError(.fileDoesNotExist)); return
        }
        let ext = file.pathExtension.lowercased()
        let mime = Self.mimeTypes[ext] ?? UTType(filenameExtension: ext)?.preferredMIMEType ?? "application/octet-stream"
        // Files beside the document carry a header that lets the page read pictures back, to put them in copies and exports.
        if url.host == "file", let r = HTTPURLResponse(url: url, statusCode: 200, httpVersion: "HTTP/1.1", headerFields:
            ["Content-Type": mime, "Content-Length": String(data.count), "Access-Control-Allow-Origin": "*"]) {
            task.didReceive(r)
            task.didReceive(data)
            task.didFinish()
            return
        }
        task.didReceive(URLResponse(url: url, mimeType: mime, expectedContentLength: data.count, textEncodingName: mime.hasPrefix("text/") ? "utf-8" : nil))
        task.didReceive(data)
        task.didFinish()
    }
    func webView(_ webView: WKWebView, stop task: WKURLSchemeTask) {}
}

// Avoids a retain cycle between the web view's content controller and the document.
final class WeakMessageHandler: NSObject, WKScriptMessageHandler {
    weak var target: WKScriptMessageHandler?
    init(_ target: WKScriptMessageHandler) { self.target = target }
    func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) {
        target?.userContentController(c, didReceive: m)
    }
}

// Markdown files dropped on a window open as documents instead of going to the page.
final class DropWebView: WKWebView {
    private func markdownURLs(_ info: NSDraggingInfo) -> [URL] {
        let urls = info.draggingPasteboard.readObjects(forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true]) as? [URL] ?? []
        return urls.filter { markdownExtensions.contains($0.pathExtension.lowercased()) }
    }
    override func draggingEntered(_ s: NSDraggingInfo) -> NSDragOperation { markdownURLs(s).isEmpty ? super.draggingEntered(s) : .copy }
    override func draggingUpdated(_ s: NSDraggingInfo) -> NSDragOperation { markdownURLs(s).isEmpty ? super.draggingUpdated(s) : .copy }
    override func performDragOperation(_ s: NSDraggingInfo) -> Bool {
        let urls = markdownURLs(s)
        if urls.isEmpty { return super.performDragOperation(s) }
        for u in urls { NSDocumentController.shared.openDocument(withContentsOf: u, display: true) { _, _, _ in } }
        return true
    }
}

@objc(MarkdownDocument)
final class MarkdownDocument: NSDocument, WKScriptMessageHandler, WKNavigationDelegate {
    var text = ""
    var isGuide = false
    var suggestedName: String?   // for documents made from pasted markdown or a web address
    private var web: WKWebView?
    private var ready = false

    override class var autosavesInPlace: Bool { true }

    override var displayName: String! {
        get { fileURL == nil ? (isGuide ? "Markdown Guide" : suggestedName ?? super.displayName) : super.displayName }
        set { super.displayName = newValue }
    }

    override func read(from data: Data, ofType typeName: String) throws {
        var s = String(decoding: data, as: UTF8.self)
        if s.hasPrefix("\u{FEFF}") { s.removeFirst() }
        text = s
        if ready { DispatchQueue.main.async { self.push(reload: true) } }
    }

    override func data(ofType typeName: String) throws -> Data { Data(text.utf8) }

    override var fileURL: URL? {
        didSet {
            if ready { DispatchQueue.main.async { self.push(reload: true) } }
            (NSApp.delegate as? AppDelegate)?.sessionChanged()
        }
    }

    // An empty window nobody has typed in: the start page. It gives way when a file is opened.
    var isBlank: Bool { fileURL == nil && !isGuide && suggestedName == nil && text.isEmpty }

    override func close() {
        super.close()
        (NSApp.delegate as? AppDelegate)?.sessionChanged()
    }

    override func makeWindowControllers() {
        let cfg = WKWebViewConfiguration()
        cfg.setURLSchemeHandler(SchemeHandler(webRoot: Bundle.main.resourceURL!.appendingPathComponent("web")), forURLScheme: "mdr")
        cfg.userContentController.add(WeakMessageHandler(self), name: "mdr")
        let wv = DropWebView(frame: NSRect(x: 0, y: 0, width: 1200, height: 800), configuration: cfg)
        wv.navigationDelegate = self
        wv.setValue(false, forKey: "drawsBackground")
        web = wv

        let win = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1200, height: 800),
                           styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        win.contentView = wv
        win.minSize = NSSize(width: 420, height: 360)
        win.tabbingMode = .preferred
        win.appearance = NSAppearance(named: .aqua)  // black on white, whatever the system appearance
        win.center()
        addWindowController(NSWindowController(window: win))
        wv.load(URLRequest(url: URL(string: "mdr://app/index.html")!))
        if fileURL != nil, let app = NSApp.delegate as? AppDelegate {
            app.sessionChanged()
            DispatchQueue.main.async { app.closeBlankDocuments(except: self) }  // once this one has joined the window's tabs
        }
    }

    // Sends the document to the page.
    func push(reload: Bool) {
        guard ready, let web else { return }
        var p: [String: Any] = ["name": displayName ?? "Untitled", "text": text, "reload": reload, "guide": isGuide && text.isEmpty]
        if let url = fileURL {
            let dir = url.deletingLastPathComponent()
            p["path"] = url.path
            p["dir"] = dir.path
            p["rel"] = url.lastPathComponent
            p["files"] = Self.markdownFiles(in: dir)
        }
        guard let data = try? JSONSerialization.data(withJSONObject: p), let json = String(data: data, encoding: .utf8) else { return }
        web.evaluateJavaScript("window.mdrNative && window.mdrNative.load(\(json))")
    }

    // Markdown files in the document's folder and up to two levels below, for the sidebar.
    static func markdownFiles(in dir: URL) -> [String] {
        let base = dir.path.hasSuffix("/") ? dir.path : dir.path + "/"
        guard let en = FileManager.default.enumerator(at: dir, includingPropertiesForKeys: [.isDirectoryKey],
                                                      options: [.skipsHiddenFiles, .skipsPackageDescendants]) else { return [] }
        var out: [String] = []
        var seen = 0
        for case let u as URL in en {
            seen += 1
            if seen > 5000 || out.count >= 400 { break }
            let isDir = (try? u.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory ?? false
            if isDir {
                if en.level >= 3 || ["node_modules", "build", "dist", "Pods", "DerivedData"].contains(u.lastPathComponent) { en.skipDescendants() }
                continue
            }
            if markdownExtensions.contains(u.pathExtension.lowercased()), u.path.hasPrefix(base) {
                out.append(String(u.path.dropFirst(base.count)))
            }
        }
        return out.sorted { $0.localizedStandardCompare($1) == .orderedAscending }
    }

    func userContentController(_ c: WKUserContentController, didReceive msg: WKScriptMessage) {
        guard let m = msg.body as? [String: Any], let type = m["type"] as? String else { return }
        switch type {
        case "ready":
            ready = true
            push(reload: false)
        case "change":
            guard let t = m["text"] as? String, t != text else { return }
            text = t
            if (m["quiet"] as? Bool) != true { updateChangeCount(.changeDone) }
        case "open":
            guard let p = m["path"] as? String else { return }
            let u = URL(fileURLWithPath: p)
            guard markdownExtensions.contains(u.pathExtension.lowercased()), FileManager.default.fileExists(atPath: p) else { NSSound.beep(); return }
            NSDocumentController.shared.openDocument(withContentsOf: u, display: true) { _, _, err in
                if let err { NSApp.presentError(err) }
            }
        case "openPanel":
            NSDocumentController.shared.openDocument(nil)
        case "new":
            NSDocumentController.shared.newDocument(nil)
        case "url":
            if let s = m["url"] as? String, let u = URL(string: s), ["http", "https", "mailto"].contains(u.scheme?.lowercased() ?? "") {
                NSWorkspace.shared.open(u)
            }
        case "guide":
            (NSApp.delegate as? AppDelegate)?.showGuide(nil)
        case "copy":
            if let t = m["text"] as? String {
                NSPasteboard.general.clearContents()
                NSPasteboard.general.setString(t, forType: .string)
            }
        case "copyRich":
            // Rich text for Pages, Word and Mail, HTML for web apps such as Google Docs, markdown for plain text fields.
            let pb = NSPasteboard.general
            pb.clearContents()
            if let rtf = m["rtf"] as? String { pb.setData(Data(rtf.utf8), forType: .rtf) }
            if let html = m["html"] as? String { pb.setString(html, forType: .html) }
            if let t = m["text"] as? String { pb.setString(t, forType: .string) }
        case "theme":
            let dark = (m["dark"] as? Bool) == true
            web?.window?.appearance = (m["mode"] as? String) == "auto" ? nil : NSAppearance(named: dark ? .darkAqua : .aqua)
        case "print":
            runPrint(savingTo: nil)
        case "pdf":
            exportPDF(name: m["name"] as? String ?? "Document.pdf")
        case "export":
            if let name = m["name"] as? String, let t = m["text"] as? String { export(name: name, text: t) }
        case "newWith":
            if let t = m["text"] as? String { (NSApp.delegate as? AppDelegate)?.newDocument(text: t, name: m["name"] as? String) }
        case "fetch":
            fetch(m["url"] as? String ?? "", id: m["id"])
        case "pickFolder":
            pickFolder(id: m["id"])
        case "listDir":
            listFolder(m["path"] as? String ?? "", id: m["id"])
        default: break
        }
    }

    // Answers a question the page asked (see `ask` in the page).
    private func reply(_ id: Any?, _ result: [String: Any]) {
        guard let id = id as? Int, let data = try? JSONSerialization.data(withJSONObject: result),
              let json = String(data: data, encoding: .utf8) else { return }
        js("reply(\(id), \(json))")
    }

    // Printing uses the page's print styles. With a file to save to, it writes a paged PDF without showing the print panel.
    private func runPrint(savingTo pdf: URL?) {
        guard let web, let win = web.window else { js("printed()"); return }
        let info = printInfo.copy() as! NSPrintInfo
        info.horizontalPagination = .fit
        info.verticalPagination = .automatic
        info.isHorizontallyCentered = false
        info.isVerticallyCentered = false
        info.topMargin = 50; info.bottomMargin = 50; info.leftMargin = 46; info.rightMargin = 46
        if let pdf {
            info.jobDisposition = .save
            info.dictionary().setValue(pdf, forKey: NSPrintInfo.AttributeKey.jobSavingURL.rawValue)
        }
        let op = web.printOperation(with: info)
        op.showsPrintPanel = pdf == nil
        op.showsProgressPanel = true
        op.view?.frame = NSRect(origin: .zero, size: info.paperSize)
        op.runModal(for: win, delegate: self, didRun: #selector(printDidRun(_:success:contextInfo:)), contextInfo: nil)
    }

    @objc private func printDidRun(_ op: NSPrintOperation, success: Bool, contextInfo: UnsafeMutableRawPointer?) {
        js("printed()")
    }

    private func exportPDF(name: String) {
        guard let win = web?.window else { js("printed()"); return }
        let panel = NSSavePanel()
        panel.nameFieldStringValue = name
        panel.allowedContentTypes = [.pdf]
        panel.beginSheetModal(for: win) { [weak self] r in
            guard let self else { return }
            guard r == .OK, let url = panel.url else { self.js("printed()"); return }
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.4) { self.runPrint(savingTo: url) }  // after the sheet has gone
        }
    }

    // Saves text the page made (a web page, a Word document as RTF, the markdown) where the user chooses.
    private func export(name: String, text: String) {
        guard let win = web?.window else { return }
        let panel = NSSavePanel()
        panel.nameFieldStringValue = name
        if let type = UTType(filenameExtension: (name as NSString).pathExtension) { panel.allowedContentTypes = [type] }
        panel.beginSheetModal(for: win) { r in
            guard r == .OK, let url = panel.url else { return }
            do { try Data(text.utf8).write(to: url, options: .atomic) } catch { NSApp.presentError(error) }
        }
    }

    private func fetch(_ address: String, id: Any?) {
        guard let url = URL(string: address), ["http", "https"].contains(url.scheme?.lowercased() ?? "") else {
            reply(id, ["ok": false, "error": "That is not a web address."]); return
        }
        var req = URLRequest(url: url, timeoutInterval: 20)
        req.setValue("text/markdown, text/plain, */*", forHTTPHeaderField: "Accept")
        URLSession.shared.dataTask(with: req) { [weak self] data, resp, err in
            var r: [String: Any] = ["ok": false]
            if let err {
                r["error"] = err.localizedDescription
            } else if let http = resp as? HTTPURLResponse, let data {
                r["status"] = http.statusCode
                r["mime"] = http.mimeType ?? ""
                if (200..<300).contains(http.statusCode) {
                    if data.count > 5_000_000 { r["error"] = "That file is too large to open." }
                    else { r["ok"] = true; r["text"] = String(decoding: data, as: UTF8.self) }
                }
            }
            let result = r
            DispatchQueue.main.async { self?.reply(id, result) }
        }.resume()
    }

    private func pickFolder(id: Any?) {
        guard let win = web?.window else { reply(id, [:]); return }
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.allowsMultipleSelection = false
        panel.prompt = "Pin"
        panel.beginSheetModal(for: win) { [weak self] r in
            if r == .OK, let url = panel.url { self?.reply(id, ["path": url.path]) } else { self?.reply(id, [:]) }
        }
    }

    // Markdown files in a pinned folder. "~" stands for the home folder.
    private func listFolder(_ path: String, id: Any?) {
        let dir = URL(fileURLWithPath: (path as NSString).expandingTildeInPath)
        var isDir: ObjCBool = false
        let exists = FileManager.default.fileExists(atPath: dir.path, isDirectory: &isDir) && isDir.boolValue
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            let files = exists ? MarkdownDocument.markdownFiles(in: dir) : []
            DispatchQueue.main.async { self?.reply(id, ["path": dir.path, "files": files, "exists": exists]) }
        }
    }

    // The page never navigates away; links are handled by the page and sent here.
    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction, decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        if action.request.url?.scheme == "mdr" { decisionHandler(.allow); return }
        if action.navigationType == .linkActivated, let u = action.request.url { NSWorkspace.shared.open(u) }
        decisionHandler(.cancel)
    }

    // Reload when another app changes the file and there are no unsaved edits here.
    override func presentedItemDidChange() {
        super.presentedItemDidChange()
        DispatchQueue.main.async { [weak self] in
            guard let self, let url = self.fileURL, !self.isDocumentEdited, !self.hasUnautosavedChanges,
                  let mod = (try? url.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate,
                  let known = self.fileModificationDate, mod > known else { return }
            try? self.revert(toContentsOf: url, ofType: self.fileType ?? markdownType)
        }
    }

    private func js(_ code: String) { web?.evaluateJavaScript("window.mdrNative && window.mdrNative.\(code)") }
    @objc func setViewMode(_ sender: NSMenuItem) { js("mode('\(["read", "split", "edit"][sender.tag])')") }
    @objc func biggerText(_ sender: Any?) { js("size(1)") }
    @objc func smallerText(_ sender: Any?) { js("size(-1)") }
    @objc func actualSizeText(_ sender: Any?) { js("size(0)") }
    @objc func toggleWidePage(_ sender: Any?) { js("size('w')") }
    @objc func toggleFileList(_ sender: Any?) { js("toggleFiles()") }
    // Menu items that the page carries out: Find, Print, Zen Mode and the rest. The command's name is the item's represented object.
    @objc func pageCommand(_ sender: NSMenuItem) {
        if let c = sender.representedObject as? String, c.allSatisfy({ $0.isLetter }) { js("cmd('\(c)')") }
    }
    @objc func showInFinder(_ sender: Any?) {
        if let u = fileURL { NSWorkspace.shared.activateFileViewerSelecting([u]) } else { NSSound.beep() }
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ n: Notification) {
        // The files that were open last time come back, as tabs of one window. A file the app was
        // launched to open stays in front of them.
        let last = (UserDefaults.standard.stringArray(forKey: "session") ?? []).filter { FileManager.default.fileExists(atPath: $0) }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.4) {
            let dc = NSDocumentController.shared
            let front = dc.documents.first
            let open = Set(dc.documents.compactMap { $0.fileURL?.path })
            let restore = last.filter { !open.contains($0) }
            var left = restore.count
            for path in restore {
                dc.openDocument(withContentsOf: URL(fileURLWithPath: path), display: true) { _, _, _ in
                    left -= 1
                    if left == 0 {
                        if let front { front.showWindows() }
                        else if dc.documents.isEmpty { dc.newDocument(nil) }
                    }
                }
            }
            guard restore.isEmpty, dc.documents.isEmpty else { return }
            let d = UserDefaults.standard
            if !d.bool(forKey: "shownGuide") { d.set(true, forKey: "shownGuide"); self.showGuide(nil) }
            else { dc.newDocument(nil) }  // an empty window with the start page, not the file chooser
        }
    }

    // The list of open files is written a moment after it changes, and not at all while quitting,
    // so the windows closing as the app quits don't empty it.
    private var quitting = false
    func sessionChanged() {
        guard !quitting else { return }
        NSObject.cancelPreviousPerformRequests(withTarget: self, selector: #selector(writeSession), object: nil)
        perform(#selector(writeSession), with: nil, afterDelay: 1.0)
    }
    @objc private func writeSession() {
        UserDefaults.standard.set(NSDocumentController.shared.documents.compactMap { $0.fileURL?.path }, forKey: "session")
    }
    func applicationWillTerminate(_ n: Notification) {
        quitting = true
        NSObject.cancelPreviousPerformRequests(withTarget: self, selector: #selector(writeSession), object: nil)
    }

    func closeBlankDocuments(except keep: NSDocument) {
        for case let d as MarkdownDocument in NSDocumentController.shared.documents where d !== keep && d.isBlank { d.close() }
    }
    func applicationShouldOpenUntitledFile(_ sender: NSApplication) -> Bool { false }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if !flag { NSDocumentController.shared.newDocument(nil) }
        return false
    }
    // A document that didn't come from a file: pasted markdown, or the text at a web address.
    func newDocument(text: String, name: String?) {
        let dc = NSDocumentController.shared
        guard let doc = try? dc.makeUntitledDocument(ofType: dc.defaultType ?? markdownType) as? MarkdownDocument else { return }
        doc.text = text
        if let name, !name.isEmpty { doc.suggestedName = (name as NSString).deletingPathExtension }
        dc.addDocument(doc)
        doc.makeWindowControllers()
        doc.showWindows()
    }
    @objc func showGuide(_ sender: Any?) {
        let dc = NSDocumentController.shared
        guard let doc = try? dc.makeUntitledDocument(ofType: dc.defaultType ?? markdownType) as? MarkdownDocument else { return }
        doc.isGuide = true
        dc.addDocument(doc)
        doc.makeWindowControllers()
        doc.showWindows()
    }
}

func buildMenu(appName: String) -> NSMenu {
    let main = NSMenu()
    func item(_ title: String, _ action: Selector?, _ key: String = "", _ mods: NSEvent.ModifierFlags = .command, tag: Int = 0) -> NSMenuItem {
        let i = NSMenuItem(title: title, action: action, keyEquivalent: key)
        i.keyEquivalentModifierMask = mods
        i.tag = tag
        return i
    }
    @discardableResult func menu(_ title: String, _ items: [NSMenuItem]) -> NSMenu {
        let m = NSMenu(title: title)
        items.forEach { m.addItem($0) }
        let holder = NSMenuItem(title: title, action: nil, keyEquivalent: "")
        holder.submenu = m
        main.addItem(holder)
        return m
    }
    // An item the page carries out (see MarkdownDocument.pageCommand).
    func page(_ title: String, _ command: String, _ key: String = "", _ mods: NSEvent.ModifierFlags = .command) -> NSMenuItem {
        let i = item(title, #selector(MarkdownDocument.pageCommand(_:)), key, mods)
        i.representedObject = command
        return i
    }

    let services = NSMenuItem(title: "Services", action: nil, keyEquivalent: "")
    services.submenu = NSMenu(title: "Services")
    NSApp.servicesMenu = services.submenu
    menu(appName, [
        item("About \(appName)", #selector(NSApplication.orderFrontStandardAboutPanel(_:))),
        .separator(),
        page("Settings…", "settings", ","),
        .separator(), services, .separator(),
        item("Hide \(appName)", #selector(NSApplication.hide(_:)), "h"),
        item("Hide Others", #selector(NSApplication.hideOtherApplications(_:)), "h", [.command, .option]),
        item("Show All", #selector(NSApplication.unhideAllApplications(_:))),
        .separator(),
        item("Quit \(appName)", #selector(NSApplication.terminate(_:)), "q"),
    ])

    let recent = NSMenuItem(title: "Open Recent", action: nil, keyEquivalent: "")
    recent.submenu = NSMenu(title: "Open Recent")
    recent.submenu!.addItem(item("Clear Menu", #selector(NSDocumentController.clearRecentDocuments(_:))))
    menu("File", [
        item("New", #selector(NSDocumentController.newDocument(_:)), "n"),
        item("Open…", #selector(NSDocumentController.openDocument(_:)), "o"),
        page("Open Quickly…", "open", "o", [.command, .shift]),
        page("Open Web Address…", "url"),
        page("Paste Markdown…", "paste", "v", [.command, .shift]),
        recent, .separator(),
        item("Close", #selector(NSWindow.performClose(_:)), "w"),
        item("Save…", #selector(NSDocument.save(_:)), "s"),
        item("Duplicate", #selector(NSDocument.duplicate(_:)), "s", [.command, .shift]),
        item("Rename…", #selector(NSDocument.rename(_:))),
        item("Move To…", #selector(NSDocument.move(_:))),
        item("Revert To Saved", #selector(NSDocument.revertToSaved(_:))),
        .separator(),
        item("Show in Finder", #selector(MarkdownDocument.showInFinder(_:)), "r", [.command, .shift]),
        .separator(),
        page("Export as PDF…", "pdf"),
        page("Export as Word Document (RTF)…", "exportRtf"),
        page("Export as Web Page…", "exportHtml"),
        page("Print…", "print", "p"),
    ])
    menu("Edit", [
        item("Undo", Selector(("undo:")), "z"),
        item("Redo", Selector(("redo:")), "z", [.command, .shift]),
        .separator(),
        item("Cut", #selector(NSText.cut(_:)), "x"),
        item("Copy", #selector(NSText.copy(_:)), "c"),
        item("Paste", #selector(NSText.paste(_:)), "v"),
        item("Select All", #selector(NSText.selectAll(_:)), "a"),
        .separator(),
        page("Copy as Rich Text", "rich", "c", [.command, .shift]),
        page("Copy as Markdown", "copyMd"),
        page("Copy as HTML", "copyHtml"),
        .separator(),
        page("Find…", "find", "f"),
        page("Find Next", "findNext", "g"),
        page("Find Previous", "findPrev", "g", [.command, .shift]),
    ])
    menu("View", [
        item("Read", #selector(MarkdownDocument.setViewMode(_:)), "1", tag: 0),
        item("Split", #selector(MarkdownDocument.setViewMode(_:)), "2", tag: 1),
        item("Edit", #selector(MarkdownDocument.setViewMode(_:)), "3", tag: 2),
        .separator(),
        item("Show or Hide File List", #selector(MarkdownDocument.toggleFileList(_:)), "s", [.command, .control]),
        item("Wide Page", #selector(MarkdownDocument.toggleWidePage(_:))),
        page("Zen Mode", "zen", "f", [.command, .shift]),
        page("Present as Slides", "present"),
        page("Light, Dark or Automatic", "theme"),
        .separator(),
        item("Bigger Text", #selector(MarkdownDocument.biggerText(_:)), "+"),
        item("Smaller Text", #selector(MarkdownDocument.smallerText(_:)), "-"),
        item("Actual Size", #selector(MarkdownDocument.actualSizeText(_:)), "0"),
        .separator(),
        item("Enter Full Screen", #selector(NSWindow.toggleFullScreen(_:)), "f", [.command, .control]),
    ])
    let window = menu("Window", [
        item("Minimize", #selector(NSWindow.performMiniaturize(_:)), "m"),
        item("Zoom", #selector(NSWindow.performZoom(_:))),
        .separator(),
        item("Show Previous Tab", #selector(NSWindow.selectPreviousTab(_:)), "{"),
        item("Show Next Tab", #selector(NSWindow.selectNextTab(_:)), "}"),
        item("Merge All Windows", #selector(NSWindow.mergeAllWindows(_:))),
        .separator(),
        item("Bring All to Front", #selector(NSApplication.arrangeInFront(_:))),
    ])
    NSApp.windowsMenu = window
    let help = menu("Help", [item("\(appName) Guide", #selector(AppDelegate.showGuide(_:)), "?")])
    NSApp.helpMenu = help
    return main
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.regular)
app.mainMenu = buildMenu(appName: "Markdown Reader")
app.run()
