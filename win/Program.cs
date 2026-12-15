// Markdown Reader for Windows: shows the same page as the Mac app (web/index.html) in WebView2.
// One window with a tab for each file. Edits save to the file as you type, like the Mac app.
// One copy of the app runs: opening another file hands it to the copy already running, and
// the files open when it quits come back the next time.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace MarkdownReader
{
    static class App
    {
        public const string Name = "Markdown Reader";
        public static readonly string[] Extensions = { ".md", ".markdown", ".mdown", ".mkd", ".mkdn" };
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
        public static readonly string WebDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
        public static MainForm Window;   // the window; null until the first document opens
        static List<DocumentView> Docs => Window == null ? new List<DocumentView>() : Window.Docs;
        public static Icon Icon;
        static Task<CoreWebView2Environment> env;
        static readonly ApplicationContext context = new ApplicationContext();

        static readonly string SessionFile = Path.Combine(DataDir, "session.txt");
        static readonly string PipeName = "MarkdownReader." + Environment.UserName;
        static Mutex single;
        static SynchronizationContext ui;
        public static bool Exiting;   // the window is closing: leave the list of open files as it was

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        // Set by --selftest: the tab showing SelfTestFile reports what the page drew to SelfTestOutput, then the app quits.
        public static string SelfTestOutput, SelfTestFile;

        public static bool IsMarkdown(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

        // One WebView2 environment for every tab; its data (view mode, text size) lives in %LOCALAPPDATA%.
        public static Task<CoreWebView2Environment> Environment2 =>
            env ?? (env = CoreWebView2Environment.CreateAsync(null, Path.Combine(DataDir, "WebView2")));

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Directory.CreateDirectory(DataDir);
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;  // for Open Web Address
            using (var s = typeof(App).Assembly.GetManifestResourceStream("app.ico")) Icon = new Icon(s);

            if (args.Length == 3 && args[0] == "--selftest")
            {
                SelfTestOutput = Path.GetFullPath(args[2]);
                SelfTestFile = Path.GetFullPath(args[1]);
                Open(SelfTestFile);
                // A second tab, then back to the first, so the test also covers tabs.
                var other = Path.Combine(Path.GetDirectoryName(SelfTestFile), "other.md");
                if (File.Exists(other)) { Open(other); Open(SelfTestFile); }
                Application.Run(context);
                return File.Exists(SelfTestOutput) && File.ReadAllText(SelfTestOutput).Contains("\"ok\":true") ? 0 : 1;
            }

            if (!File.Exists(Path.Combine(WebDir, "index.html")))
            {
                MessageBox.Show("The app's page is missing from\n" + WebDir + "\n\nReinstall Markdown Reader.", Name,
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            // A second copy passes its files to the first and leaves. If that fails, it carries on by itself.
            bool first = true;
            try { single = new Mutex(true, "Local\\" + PipeName, out first); } catch (Exception) { }
            if (!first && SendToFirst(args)) return 0;

            // The files that were open last time come back first, so a file named now ends up in front.
            if (first)
            {
                try { foreach (var p in File.ReadAllLines(SessionFile)) if (File.Exists(p)) Open(p); } catch (Exception) { }
            }
            foreach (var a in args) if (File.Exists(a)) Open(a);
            if (first) Listen();
            if (Window == null)
            {
                var flag = Path.Combine(DataDir, "shown-guide");
                if (!File.Exists(flag)) { File.WriteAllText(flag, ""); ShowGuide(); }
                else New();  // an empty window with the start page, not the file chooser
            }
            if (Window == null) return 0;
            Application.Run(context);
            return 0;
        }

        static void Add(DocumentView v)
        {
            if (Window == null)
            {
                Window = new MainForm();
                Window.FormClosed += (s, e) => context.ExitThread();
                Window.Show();
                ui = SynchronizationContext.Current;
            }
            if (Window.IsDisposed) return;
            Window.AddTab(v);
            SaveSession();
        }

        // The open files, one per line, in tab order.
        public static void SaveSession()
        {
            if (Exiting || SelfTestOutput != null || single == null || Window == null || Window.TabCount == 0) return;
            try { File.WriteAllLines(SessionFile, Docs.Where(d => d.FilePath != null).Select(d => d.FilePath)); } catch (Exception) { }
        }

        static bool SendToFirst(string[] args)
        {
            try
            {
                AllowSetForegroundWindow(-1);  // let the running copy bring its window forward
                using (var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    pipe.Connect(3000);
                    var bytes = Encoding.UTF8.GetBytes(string.Join("\n", args.Where(File.Exists).Select(Path.GetFullPath)));
                    pipe.Write(bytes, 0, bytes.Length);
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        // Waits for other copies of the app to pass on the files they were asked to open.
        static void Listen()
        {
            var t = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        string text;
                        using (var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1))
                        {
                            pipe.WaitForConnection();
                            using (var r = new StreamReader(pipe, Encoding.UTF8)) text = r.ReadToEnd();
                        }
                        var paths = text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (ui != null) ui.Post(_ => Receive(paths), null);
                    }
                    catch (Exception) { Thread.Sleep(500); }
                }
            }) { IsBackground = true };
            t.Start();
        }

        static void Receive(string[] paths)
        {
            try
            {
                foreach (var p in paths) if (File.Exists(p)) Open(p);
                if (paths.Length == 0) Front(null);
            }
            catch (Exception) { }
        }

        // Brings the window forward, showing the given tab if there is one.
        public static void Front(DocumentView v)
        {
            if (Window == null || Window.IsDisposed) return;
            if (v != null) Window.Select(v);
            if (Window.WindowState == FormWindowState.Minimized) Window.WindowState = FormWindowState.Normal;
            Window.Activate();
            SetForegroundWindow(Window.Handle);
        }

        public static void Open(string path)
        {
            path = Path.GetFullPath(path);
            var open = Docs.FirstOrDefault(d => string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (open != null) { Front(open); return; }
            var v = new DocumentView(path, false);
            Add(v);
            Front(v);
            // The empty start tab gives way to the first file opened.
            foreach (var b in Docs.Where(x => x != v && x.IsBlank)) Window.CloseTab(b, true);
        }

        public static void New() => Add(new DocumentView(null, false));

        // A document that didn't come from a file: pasted markdown, or the text at a web address.
        public static void NewWith(string text, string name) => Add(new DocumentView(null, false, text, name));

        public static void ShowGuide() => Add(new DocumentView(null, true));

        public static void OpenPanel(IWin32Window owner)
        {
            using (var d = new OpenFileDialog
            {
                Title = "Open",
                Multiselect = true,
                Filter = "Markdown files|*.md;*.markdown;*.mdown;*.mkd;*.mkdn|Text files|*.txt|All files|*.*",
            })
            {
                if (d.ShowDialog(owner) == DialogResult.OK) foreach (var f in d.FileNames) Open(f);
            }
        }

        // Paths go to the page as /C:/Users/... so the page can treat them like the Mac's /Users/...
        public static string ToPage(string path) => "/" + path.Replace('\\', '/');

        public static string FromPage(string p)
        {
            if (p.Length > 2 && p[0] == '/' && p[2] == ':') p = p.Substring(1);
            return Path.GetFullPath(p.Replace('/', '\\'));
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int StrCmpLogicalW(string a, string b);

        static readonly HashSet<string> skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "node_modules", "build", "dist", "bin", "obj", "packages", "Pods", "DerivedData" };

        // Markdown files in the folder and up to two levels below, for the file list beside the page.
        public static List<string> MarkdownFiles(string dir)
        {
            var found = new List<string>();
            var seen = 0;
            void Walk(string d, string rel, int depth)
            {
                if (found.Count >= 400 || seen > 5000) return;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(d))
                    {
                        if (++seen > 5000 || found.Count >= 400) return;
                        if (IsMarkdown(f) && (File.GetAttributes(f) & FileAttributes.Hidden) == 0) found.Add(rel + Path.GetFileName(f));
                    }
                    if (depth >= 2) return;
                    foreach (var sub in Directory.EnumerateDirectories(d))
                    {
                        var n = Path.GetFileName(sub);
                        if (n.StartsWith(".") || skipDirs.Contains(n) || (File.GetAttributes(sub) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        Walk(sub, rel + n + "/", depth + 1);
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            Walk(dir, "", 0);
            found.Sort(StrCmpLogicalW);
            return found;
        }
    }
}
