// Markdown Reader for Windows: shows the same page as the Mac app (web/index.html) in WebView2.
// Each window is one file. Edits save to the file as you type, like the Mac app.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
        public static readonly List<DocumentForm> Forms = new List<DocumentForm>();
        public static Icon Icon;
        static Task<CoreWebView2Environment> env;
        static readonly ApplicationContext context = new ApplicationContext();

        // Set by --selftest: the window reports what the page drew to this file, then the app quits.
        public static string SelfTestOutput;

        public static bool IsMarkdown(string path) => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

        // One WebView2 environment for every window; its data (view mode, text size) lives in %LOCALAPPDATA%.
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
                Open(args[1]);
                Application.Run(context);
                return File.Exists(SelfTestOutput) && File.ReadAllText(SelfTestOutput).Contains("\"ok\":true") ? 0 : 1;
            }

            if (!File.Exists(Path.Combine(WebDir, "index.html")))
            {
                MessageBox.Show("The app's page is missing from\n" + WebDir + "\n\nReinstall Markdown Reader.", Name,
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            foreach (var a in args) if (File.Exists(a)) Open(a);
            if (Forms.Count == 0)
            {
                var flag = Path.Combine(DataDir, "shown-guide");
                if (!File.Exists(flag)) { File.WriteAllText(flag, ""); ShowGuide(); }
                else New();  // an empty window with the start page, not the file chooser
            }
            if (Forms.Count == 0) return 0;
            Application.Run(context);
            return 0;
        }

        static void Add(DocumentForm f)
        {
            Forms.Add(f);
            f.FormClosed += (s, e) => { Forms.Remove(f); if (Forms.Count == 0) context.ExitThread(); };
            f.Show();
        }

        public static void Open(string path)
        {
            path = Path.GetFullPath(path);
            var open = Forms.FirstOrDefault(f => string.Equals(f.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (open != null) { open.Activate(); return; }
            Add(new DocumentForm(path, false));
        }

        public static void New() => Add(new DocumentForm(null, false));

        // A document that didn't come from a file: pasted markdown, or the text at a web address.
        public static void NewWith(string text, string name) => Add(new DocumentForm(null, false, text, name));

        public static void ShowGuide() => Add(new DocumentForm(null, true));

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
