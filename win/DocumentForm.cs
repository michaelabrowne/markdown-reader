// One window, one markdown file, shown by the page in web/index.html.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MarkdownReader
{
    sealed class DocumentForm : Form
    {
        public string FilePath { get; private set; }
        readonly bool isGuide;
        string text = "", savedText = "";
        bool crlf, dirty, ready;
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };
        readonly MenuStrip menu = new MenuStrip();
        readonly Timer autosave = new Timer { Interval = 800 };
        readonly Timer diskCheck = new Timer { Interval = 300 };
        FileSystemWatcher watcher;
        static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public DocumentForm(string path, bool guide)
        {
            isGuide = guide;
            Icon = App.Icon;
            StartPosition = FormStartPosition.WindowsDefaultLocation;
            AutoScaleMode = AutoScaleMode.Dpi;
            Size = LogicalToDeviceUnits(new Size(1200, 800));
            MinimumSize = LogicalToDeviceUnits(new Size(420, 360));
            KeyPreview = true;

            BuildMenu();
            Controls.Add(web);
            Controls.Add(menu);
            MainMenuStrip = menu;

            autosave.Tick += (s, e) => { autosave.Stop(); if (dirty && FilePath != null) Save(); };
            diskCheck.Tick += (s, e) => { diskCheck.Stop(); ReloadIfChanged(); };

            if (path != null) LoadFile(path);
            UpdateTitle();
            _ = StartWeb();
        }

        // ---- the page ----

        async Task StartWeb()
        {
            try
            {
                await web.EnsureCoreWebView2Async(await App.Environment2);
            }
            catch (Exception e)
            {
                MessageBox.Show(this, "Markdown Reader needs the Microsoft Edge WebView2 Runtime, which comes with Windows 10 and 11.\n" +
                                "Get it from https://developer.microsoft.com/microsoft-edge/webview2/\n\n" + e.Message,
                                App.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            var core = web.CoreWebView2;
            var st = core.Settings;
            st.AreBrowserAcceleratorKeysEnabled = false;   // no F5 reload, Ctrl+P, Ctrl+F; editing keys still work
            st.IsZoomControlEnabled = false;               // Ctrl+plus/minus change the text size instead
            st.IsStatusBarEnabled = false;
            st.AreDevToolsEnabled = Debugger.IsAttached;
            st.IsWebMessageEnabled = true;

            core.SetVirtualHostNameToFolderMapping("app.mdr", App.WebDir, CoreWebView2HostResourceAccessKind.Allow);
            core.AddWebResourceRequestedFilter("https://file.mdr/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += ServeLocalFile;
            core.WebMessageReceived += OnMessage;
            core.NavigationStarting += OnNavigationStarting;
            core.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
            web.AcceleratorKeyPressed += OnAcceleratorKey;
            if (App.SelfTestOutput != null) core.NavigationCompleted += (s, e) => _ = SelfTest();
            core.Navigate("https://app.mdr/index.html");
        }

        // Images and other files beside the document, asked for as https://file.mdr/C%3A/Users/...
        void ServeLocalFile(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            var env = web.CoreWebView2.Environment;
            try
            {
                var path = App.FromPage(Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath));
                if (File.Exists(path))
                {
                    var data = new MemoryStream(File.ReadAllBytes(path));
                    e.Response = env.CreateWebResourceResponse(data, 200, "OK", "Content-Type: " + MimeType(path));
                    return;
                }
            }
            catch (Exception) { }
            e.Response = env.CreateWebResourceResponse(null, 404, "Not Found", "");
        }

        static string MimeType(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".svg": return "image/svg+xml";
                case ".bmp": return "image/bmp";
                case ".ico": return "image/x-icon";
                case ".avif": return "image/avif";
                default: return "application/octet-stream";
            }
        }

        // The page never navigates away. Files dropped on the window arrive here as file:// navigations.
        void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            var uri = e.Uri;
            if (uri.StartsWith("https://app.mdr/", StringComparison.OrdinalIgnoreCase)) return;
            e.Cancel = true;
            if (uri.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                var path = new Uri(uri).LocalPath;
                if (App.IsMarkdown(path) && File.Exists(path)) BeginInvoke((Action)(() => App.Open(path)));
                return;
            }
            if (e.IsUserInitiated) OpenExternal(uri);
        }

        static void OpenExternal(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return;
            if (u.Scheme != "http" && u.Scheme != "https" && u.Scheme != "mailto") return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch (Exception) { }
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> m;
            try { m = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson); } catch (Exception) { return; }
            string Str(string k) => m.TryGetValue(k, out var v) ? v as string : null;
            switch (Str("type"))
            {
                case "ready":
                    ready = true;
                    Push(false);
                    break;
                case "change":
                    var t = Str("text");
                    if (t == null || t == text) return;
                    text = t;
                    if (!(m.TryGetValue("quiet", out var q) && q is bool b && b))
                    {
                        dirty = true;
                        UpdateTitle();
                        autosave.Stop(); autosave.Start();
                    }
                    else if (FilePath == null) savedText = text;  // the guide filled in by the page
                    break;
                case "open":
                    var p = Str("path");
                    if (p == null) return;
                    try { p = App.FromPage(p); } catch (Exception) { return; }
                    if (App.IsMarkdown(p) && File.Exists(p)) App.Open(p); else System.Media.SystemSounds.Beep.Play();
                    break;
                case "openPanel": App.OpenPanel(this); break;
                case "new": App.New(); break;
                case "url": OpenExternal(Str("url")); break;
                case "guide": App.ShowGuide(); break;
                case "copy":
                    var c = Str("text");
                    if (!string.IsNullOrEmpty(c)) Clipboard.SetText(c);
                    break;
            }
        }

        // Sends the document to the page.
        void Push(bool reload)
        {
            if (!ready) return;
            var p = new Dictionary<string, object>
            {
                ["name"] = DisplayName, ["text"] = text, ["reload"] = reload, ["guide"] = isGuide && FilePath == null && text.Length == 0,
            };
            if (FilePath != null)
            {
                var dir = Path.GetDirectoryName(FilePath);
                p["path"] = App.ToPage(FilePath);
                p["dir"] = App.ToPage(dir.TrimEnd('\\'));
                p["rel"] = Path.GetFileName(FilePath);
                p["files"] = App.MarkdownFiles(dir);
            }
            Js("load(" + json.Serialize(p) + ")");
        }

        void Js(string call)
        {
            if (web.CoreWebView2 != null) _ = web.CoreWebView2.ExecuteScriptAsync("window.mdrNative && window.mdrNative." + call);
        }

        void Exec(string script)
        {
            if (web.CoreWebView2 != null) _ = web.CoreWebView2.ExecuteScriptAsync(script);
        }

        // ---- the file ----

        string DisplayName => FilePath != null ? Path.GetFileName(FilePath) : isGuide ? "Markdown Guide" : "Untitled";

        void UpdateTitle() => Text = (dirty ? "*" : "") + DisplayName + " - " + App.Name;

        void LoadFile(string path)
        {
            var s = ReadText(path);
            crlf = s.Contains("\r\n");
            text = savedText = crlf ? s.Replace("\r\n", "\n") : s;
            dirty = false;
            SetPath(path);
        }

        static string ReadText(string path)
        {
            for (var i = 0; ; i++)
            {
                try
                {
                    var s = File.ReadAllText(path, new UTF8Encoding(false));
                    return s.Length > 0 && s[0] == '﻿' ? s.Substring(1) : s;
                }
                catch (IOException) when (i < 5) { System.Threading.Thread.Sleep(60); }  // another app is still writing it
            }
        }

        void SetPath(string path)
        {
            FilePath = path;
            watcher?.Dispose();
            watcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                SynchronizingObject = this,
            };
            FileSystemEventHandler changed = (s, e) => { diskCheck.Stop(); diskCheck.Start(); };
            watcher.Changed += changed;
            watcher.Created += changed;
            watcher.Renamed += (s, e) => { diskCheck.Stop(); diskCheck.Start(); };  // editors that save by renaming a temporary file
            watcher.EnableRaisingEvents = true;
        }

        // Reload when another app changes the file and there are no unsaved edits here.
        void ReloadIfChanged()
        {
            if (FilePath == null || dirty || !File.Exists(FilePath)) return;
            string s;
            try { s = ReadText(FilePath); } catch (Exception) { return; }
            if (s.Replace("\r\n", "\n") == savedText) return;
            LoadFile(FilePath);
            UpdateTitle();
            Push(true);
        }

        bool Save()
        {
            if (FilePath == null) return SaveAs();
            try
            {
                File.WriteAllText(FilePath, crlf ? text.Replace("\n", "\r\n") : text, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                autosave.Stop();
                MessageBox.Show(this, "Couldn't save " + DisplayName + ".\n\n" + e.Message, App.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            savedText = text;
            dirty = false;
            UpdateTitle();
            return true;
        }

        bool SaveAs()
        {
            using (var d = new SaveFileDialog
            {
                Title = "Save As",
                Filter = "Markdown files|*.md|All files|*.*",
                FileName = FilePath != null ? Path.GetFileName(FilePath) : isGuide ? "Markdown guide.md" : "Untitled.md",
                InitialDirectory = FilePath != null ? Path.GetDirectoryName(FilePath) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                var old = FilePath;
                FilePath = d.FileName;
                if (!Save()) { FilePath = old; return false; }
                SetPath(d.FileName);
                Push(true);
                return true;
            }
        }

        void Revert()
        {
            if (FilePath == null || !File.Exists(FilePath)) { System.Media.SystemSounds.Beep.Play(); return; }
            autosave.Stop();
            LoadFile(FilePath);
            UpdateTitle();
            Push(true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (dirty && FilePath != null) { if (!Save()) e.Cancel = true; }
            else if (dirty && text.Trim().Length > 0)
            {
                var r = MessageBox.Show(this, "Save changes to " + DisplayName + "?", App.Name, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel || (r == DialogResult.Yes && !SaveAs())) e.Cancel = true;
            }
            if (!e.Cancel) { watcher?.Dispose(); autosave.Dispose(); diskCheck.Dispose(); }
            base.OnFormClosing(e);
        }

        // ---- menus and keys ----

        void BuildMenu()
        {
            ToolStripMenuItem Item(string text, Action act, Keys keys = Keys.None, string shown = null)
            {
                var i = new ToolStripMenuItem(text, null, (s, e) => act());
                if (keys != Keys.None) i.ShortcutKeys = keys;
                if (shown != null) i.ShortcutKeyDisplayString = shown;
                return i;
            }
            ToolStripMenuItem Menu(string text, params ToolStripItem[] items)
            {
                var m = new ToolStripMenuItem(text);
                m.DropDownItems.AddRange(items);
                menu.Items.Add(m);
                return m;
            }
            ToolStripSeparator Sep() => new ToolStripSeparator();

            Menu("&File",
                Item("&New", App.New, Keys.Control | Keys.N),
                Item("&Open…", () => App.OpenPanel(this), Keys.Control | Keys.O),
                Sep(),
                Item("&Save", () => Save(), Keys.Control | Keys.S),
                Item("Save &As…", () => SaveAs(), Keys.Control | Keys.Shift | Keys.S),
                Item("&Revert to Saved", Revert),
                Sep(),
                Item("Show in &Explorer", ShowInExplorer, Keys.Control | Keys.Shift | Keys.R),
                Sep(),
                Item("&Close", Close, Keys.Control | Keys.W),
                Item("E&xit", ExitAll));
            // Editing keys go straight to the page; these menu items only mirror them.
            Menu("&Edit",
                Item("&Undo", () => Exec("document.execCommand('undo')"), Keys.None, "Ctrl+Z"),
                Item("&Redo", () => Exec("document.execCommand('redo')"), Keys.None, "Ctrl+Y"),
                Sep(),
                Item("Cu&t", () => Exec("document.execCommand('cut')"), Keys.None, "Ctrl+X"),
                Item("&Copy", () => Exec("document.execCommand('copy')"), Keys.None, "Ctrl+C"),
                Item("&Paste", Paste, Keys.None, "Ctrl+V"),
                Item("Select &All", () => Exec("document.execCommand('selectAll')"), Keys.None, "Ctrl+A"));
            Menu("&View",
                Item("&Read", () => Js("mode('read')"), Keys.Control | Keys.D1),
                Item("&Split", () => Js("mode('split')"), Keys.Control | Keys.D2),
                Item("&Edit", () => Js("mode('edit')"), Keys.Control | Keys.D3),
                Sep(),
                Item("Show or Hide &File List", () => Js("toggleFiles()"), Keys.Control | Keys.Shift | Keys.L),
                Item("&Wide Page", () => Js("size('w')")),
                Sep(),
                Item("&Bigger Text", () => Js("size(1)"), Keys.Control | Keys.Oemplus, "Ctrl++"),
                Item("S&maller Text", () => Js("size(-1)"), Keys.Control | Keys.OemMinus, "Ctrl+-"),
                Item("&Actual Size", () => Js("size(0)"), Keys.Control | Keys.D0),
                Sep(),
                Item("F&ull Screen", ToggleFullScreen, Keys.F11));
            Menu("&Help",
                Item("Markdown Reader &Guide", App.ShowGuide, Keys.F1),
                Item("&About Markdown Reader", () => MessageBox.Show(this,
                    "Markdown Reader " + Application.ProductVersion + "\nBy Michael Browne\n\nhttps://github.com/michaelabrowne/markdown-reader",
                    App.Name, MessageBoxButtons.OK, MessageBoxIcon.Information)));
        }

        // Shortcuts pressed while the page has focus reach WebView2 first; run the matching menu item.
        void OnAcceleratorKey(object sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
        {
            if (e.KeyEventKind != CoreWebView2KeyEventKind.KeyDown && e.KeyEventKind != CoreWebView2KeyEventKind.SystemKeyDown) return;
            var key = (Keys)e.VirtualKey;
            if (key == Keys.Add) key = Keys.Oemplus;
            if (key == Keys.Subtract) key = Keys.OemMinus;
            var keys = key | ModifierKeys;
            var item = AllItems(menu.Items).FirstOrDefault(i => i.ShortcutKeys == keys && i.Enabled);
            if (item == null) return;
            e.Handled = true;
            BeginInvoke((Action)item.PerformClick);
        }

        static IEnumerable<ToolStripMenuItem> AllItems(ToolStripItemCollection items)
        {
            foreach (var i in items.OfType<ToolStripMenuItem>())
            {
                yield return i;
                foreach (var c in AllItems(i.DropDownItems)) yield return c;
            }
        }

        void Paste()
        {
            if (!Clipboard.ContainsText()) return;
            Exec("document.execCommand('insertText', false, " + json.Serialize(Clipboard.GetText()) + ")");
        }

        void ShowInExplorer()
        {
            if (FilePath == null) { System.Media.SystemSounds.Beep.Play(); return; }
            Process.Start("explorer.exe", "/select,\"" + FilePath + "\"");
        }

        static void ExitAll()
        {
            foreach (var f in App.Forms.ToList()) { f.Close(); if (!f.IsDisposed && f.Visible) return; }
        }

        FormWindowState before;
        void ToggleFullScreen()
        {
            if (FormBorderStyle != FormBorderStyle.None)
            {
                before = WindowState;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                WindowState = FormWindowState.Maximized;
                menu.Visible = false;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = before;
                menu.Visible = true;
            }
        }

        // ---- self-test (used by the Windows build on GitHub) ----

        async Task SelfTest()
        {
            await Task.Delay(4000);  // let the page render, highlight and draw diagrams
            var result = await web.CoreWebView2.ExecuteScriptAsync(@"(() => {
                const d = document.getElementById('doc');
                const imgs = [...d.querySelectorAll('img')];
                return {
                  native: document.documentElement.classList.contains('native'),
                  headings: d.querySelectorAll('h1,h2,h3').length,
                  tables: d.querySelectorAll('table').length,
                  callouts: d.querySelectorAll('blockquote.al').length,
                  highlighted: d.querySelectorAll('pre code.hljs').length,
                  diagrams: d.querySelectorAll('svg').length,
                  images: imgs.length,
                  imagesLoaded: imgs.filter(i => i.complete && i.naturalWidth > 0).length,
                  files: document.querySelectorAll('#files [data-open]').length,
                  foot: (document.querySelector('.foot') || {}).textContent,
                  font: getComputedStyle(d).fontFamily
                };
            })()");
            var r = json.Deserialize<Dictionary<string, object>>(result);
            int N(string k) => r.TryGetValue(k, out var v) && v is int i ? i : 0;
            r["title"] = Text;
            r["ok"] = r["native"] is bool nb && nb && N("headings") > 0 && N("tables") > 0 && N("images") == N("imagesLoaded") && N("images") > 0;
            File.WriteAllText(App.SelfTestOutput, json.Serialize(r));
            dirty = false;
            Close();
        }
    }
}
