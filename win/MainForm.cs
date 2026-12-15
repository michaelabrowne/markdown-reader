// The window: the menus, a row of tabs, and one document (DocumentView) in each tab.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MarkdownReader
{
    sealed class MainForm : Form
    {
        readonly MenuStrip menu = new MenuStrip();
        readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, HotTrack = true, ShowToolTips = true, Padding = new Point(10, 5) };
        const string CloseMark = "    \u2715";   // the cross at the right of each tab; a click there closes it

        public MainForm()
        {
            Icon = App.Icon;
            Text = App.Name;
            StartPosition = FormStartPosition.WindowsDefaultLocation;
            AutoScaleMode = AutoScaleMode.Dpi;
            Size = LogicalToDeviceUnits(new Size(1200, 800));
            MinimumSize = LogicalToDeviceUnits(new Size(420, 360));
            KeyPreview = true;

            BuildMenu();
            Controls.Add(tabs);
            Controls.Add(menu);
            MainMenuStrip = menu;

            tabs.SelectedIndexChanged += (s, e) => { ShowTitle(); if (Cur != null) Cur.FocusPage(); };
            tabs.MouseDown += OnTabMouseDown;
        }

        // ---- tabs ----

        public DocumentView Cur => tabs.SelectedTab == null ? null : (DocumentView)tabs.SelectedTab.Tag;
        public List<DocumentView> Docs => tabs.TabPages.Cast<TabPage>().Select(p => (DocumentView)p.Tag).ToList();
        public int TabCount => tabs.TabPages.Count;
        TabPage PageOf(DocumentView v) => tabs.TabPages.Cast<TabPage>().FirstOrDefault(p => p.Tag == v);
        static string Label(DocumentView v) => v.TabTitle.Replace("&", "&&") + CloseMark;

        public void AddTab(DocumentView v)
        {
            var page = new TabPage(Label(v)) { Tag = v, ToolTipText = v.FilePath ?? v.Title, Padding = Padding.Empty, UseVisualStyleBackColor = false, BackColor = Color.White };
            page.Controls.Add(v);
            tabs.TabPages.Add(page);
            var created = v.Handle;   // made now, so a tab that isn't showing yet can still load its page and watch its file
            tabs.SelectedTab = page;
            ShowTitle();
        }

        public void Select(DocumentView v)
        {
            var p = PageOf(v);
            if (p != null) tabs.SelectedTab = p;
        }

        public void TitleChanged(DocumentView v)
        {
            var p = PageOf(v);
            if (p == null) return;
            var label = Label(v);
            if (p.Text != label) p.Text = label;
            p.ToolTipText = v.FilePath ?? v.Title;
            if (v == Cur) ShowTitle();
        }

        void ShowTitle() => Text = Cur != null ? Cur.WindowTitle : App.Name;

        // Closes one tab. The last tab takes the window with it. With force, unsaved edits are not asked about.
        public bool CloseTab(DocumentView v, bool force = false)
        {
            var p = PageOf(v);
            if (p == null) return true;
            if (tabs.TabPages.Count == 1) { Close(); return IsDisposed; }
            if (!force) { tabs.SelectedTab = p; if (!v.CanClose()) return false; }
            v.Shutdown();
            var i = tabs.TabPages.IndexOf(p);
            tabs.TabPages.Remove(p);
            p.Dispose();
            if (tabs.TabPages.Count > 0) tabs.SelectedIndex = Math.Min(i, tabs.TabPages.Count - 1);
            ShowTitle();
            App.SaveSession();
            if (Cur != null) Cur.FocusPage();
            return true;
        }

        public void Cycle(int step)
        {
            var n = tabs.TabPages.Count;
            if (n > 1) tabs.SelectedIndex = (tabs.SelectedIndex + step + n) % n;
        }

        // A click on a tab's cross, or a middle click anywhere on it, closes it. A right click gives a short menu.
        void OnTabMouseDown(object sender, MouseEventArgs e)
        {
            for (var i = 0; i < tabs.TabPages.Count; i++)
            {
                var r = tabs.GetTabRect(i);
                if (!r.Contains(e.Location)) continue;
                var v = (DocumentView)tabs.TabPages[i].Tag;
                if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && e.X >= r.Right - LogicalToDeviceUnits(26)))
                    BeginInvoke((Action)(() => CloseTab(v)));
                else if (e.Button == MouseButtons.Right)
                {
                    tabs.SelectedIndex = i;
                    var m = new ContextMenuStrip();
                    m.Items.Add("Close", null, (s, a) => CloseTab(v));
                    m.Items.Add("Close Other Tabs", null, (s, a) => { foreach (var o in Docs) if (o != v && !CloseTab(o)) break; });
                    if (v.FilePath != null) m.Items.Add("Show in Explorer", null, (s, a) => v.ShowInExplorer());
                    m.Show(tabs, e.Location);
                }
                return;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            App.SaveSession();   // every tab, so they all come back next time
            foreach (var v in Docs)
            {
                if (v.Unsaved) Select(v);   // show which one is asking
                if (!v.CanClose()) { e.Cancel = true; break; }
            }
            if (!e.Cancel)
            {
                App.Exiting = true;
                foreach (var v in Docs) v.Shutdown();
            }
            base.OnFormClosing(e);
        }

        // ---- menus and keys ----
        // The menus act on the tab in front. The WinForms WebView2 control hands shortcut keys it doesn't
        // use to the window, so the shortcuts work while the page has focus.

        void BuildMenu()
        {
            void J(string call) { if (Cur != null) Cur.Js(call); }
            void X(string script) { if (Cur != null) Cur.Exec(script); }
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
                Item("Open &Quickly…", () => J("cmd('open')"), Keys.Control | Keys.Shift | Keys.O),
                Item("Open &Web Address…", () => J("cmd('url')")),
                Item("Paste &Markdown…", () => J("cmd('paste')"), Keys.Control | Keys.Shift | Keys.V),
                Sep(),
                Item("&Save", () => Cur?.Save(), Keys.Control | Keys.S),
                Item("Save &As…", () => Cur?.SaveAs(), Keys.Control | Keys.Shift | Keys.S),
                Item("&Revert to Saved", () => Cur?.Revert()),
                Sep(),
                Item("Show in &Explorer", () => Cur?.ShowInExplorer(), Keys.Control | Keys.Shift | Keys.R),
                Sep(),
                Item("Export as P&DF…", () => J("cmd('pdf')")),
                Item("Export as Word Document (RT&F)…", () => J("cmd('exportRtf')")),
                Item("Export as Web Pa&ge…", () => J("cmd('exportHtml')")),
                Item("&Print…", () => J("cmd('print')"), Keys.Control | Keys.P),
                Sep(),
                Item("&Close Tab", () => { if (Cur != null) CloseTab(Cur); }, Keys.Control | Keys.W),
                Item("E&xit", Close));
            // Editing keys go straight to the page; these menu items only mirror them.
            Menu("&Edit",
                Item("&Undo", () => X("document.execCommand('undo')"), Keys.None, "Ctrl+Z"),
                Item("&Redo", () => X("document.execCommand('redo')"), Keys.None, "Ctrl+Y"),
                Sep(),
                Item("Cu&t", () => X("document.execCommand('cut')"), Keys.None, "Ctrl+X"),
                Item("&Copy", () => X("document.execCommand('copy')"), Keys.None, "Ctrl+C"),
                Item("&Paste", () => Cur?.Paste(), Keys.None, "Ctrl+V"),
                Item("Select &All", () => X("document.execCommand('selectAll')"), Keys.None, "Ctrl+A"),
                Sep(),
                Item("Copy as Rich Te&xt", () => J("cmd('rich')"), Keys.Control | Keys.Shift | Keys.C),
                Item("Copy as &Markdown", () => J("cmd('copyMd')")),
                Item("Copy as &HTML", () => J("cmd('copyHtml')")),
                Sep(),
                Item("&Find…", () => J("cmd('find')"), Keys.Control | Keys.F),
                Item("Find &Next", () => J("cmd('findNext')"), Keys.F3),
                Item("Find Pre&vious", () => J("cmd('findPrev')"), Keys.Shift | Keys.F3));
            Menu("&View",
                Item("&Read", () => J("mode('read')"), Keys.Control | Keys.D1),
                Item("&Split", () => J("mode('split')"), Keys.Control | Keys.D2),
                Item("&Edit", () => J("mode('edit')"), Keys.Control | Keys.D3),
                Sep(),
                Item("Show or Hide &File List", () => J("toggleFiles()"), Keys.Control | Keys.Shift | Keys.L),
                Item("&Wide Page", () => J("size('w')")),
                Item("&Zen Mode", () => J("cmd('zen')"), Keys.Control | Keys.Shift | Keys.F),
                Item("&Present as Slides", () => J("cmd('present')")),
                Item("&Light, Dark or Automatic", () => J("cmd('theme')")),
                Item("Se&ttings…", () => J("cmd('settings')"), Keys.Control | Keys.Oemcomma, "Ctrl+,"),
                Sep(),
                Item("&Bigger Text", () => J("size(1)"), Keys.Control | Keys.Oemplus, "Ctrl++"),
                Item("S&maller Text", () => J("size(-1)"), Keys.Control | Keys.OemMinus, "Ctrl+-"),
                Item("&Actual Size", () => J("size(0)"), Keys.Control | Keys.D0),
                Sep(),
                Item("F&ull Screen", ToggleFullScreen, Keys.F11));
            // Every open file, so it is easy to get from one to another.
            var windows = Menu("&Window",
                Item("&Next Tab", () => Cycle(1), Keys.Control | Keys.Tab),
                Item("&Previous Tab", () => Cycle(-1), Keys.Control | Keys.Shift | Keys.Tab),
                Sep());
            windows.DropDownOpening += (s, e) =>
            {
                while (windows.DropDownItems.Count > 3) windows.DropDownItems.RemoveAt(3);
                foreach (var v in Docs)
                {
                    var target = v;
                    var it = Item(target.TabTitle.Replace("&", "&&"), () => Select(target));
                    it.Checked = target == Cur;
                    windows.DropDownItems.Add(it);
                }
            };
            Menu("&Help",
                Item("Markdown Reader &Guide", App.ShowGuide, Keys.F1),
                Item("&About Markdown Reader", () => MessageBox.Show(this,
                    "Markdown Reader " + Application.ProductVersion + "\nBy Michael Browne\n\nhttps://github.com/michaelabrowne/markdown-reader",
                    App.Name, MessageBoxButtons.OK, MessageBoxIcon.Information)));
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
    }
}
