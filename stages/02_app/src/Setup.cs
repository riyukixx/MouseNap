using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseNap
{
    /// The single-file installer. Copies itself along as the uninstaller. Needs no administrator rights.
    ///   (nothing)                    window with the Install button
    ///   --silencioso                 installs and opens the app
    ///   --remover [--silencioso]     removes; the settings and the history stay unless the owner says otherwise
    ///   --teste PASTA [ORIGEM]       only copies the files and cleans ORIGEM, for checking
    /// The app used to be called Lamzu Auto: that installation is replaced, and its settings and history come along.
    static class Setup
    {
        const string AppName = "MouseNap", Exe = "mousenap.exe", Remover = "desinstalar.exe";
        const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MouseNap";
        const string OldName = "Lamzu Auto", OldRegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LamzuAuto";
        static readonly string Target = Config.InstalledFolder, OldFolder = Path.Combine(Path.GetDirectoryName(Target), OldName);
        static readonly string[] Data = { "config.ini", "bateria.csv" };

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = Array.IndexOf(args, "--silencioso") >= 0;
            Application.EnableVisualStyles();
            Say.Use(Language());
            try
            {
                if (args.Length > 1 && args[0] == "--teste") { CopyFiles(args[1], args.Length > 2 ? args[2] : null); if (args.Length > 2) RemoveOldFiles(args[2], args[1]); return 0; }
                if (Array.IndexOf(args, "--remover") >= 0) return Uninstall(silent);
                if (silent) { Install(); return 0; }
                Application.Run(new SetupWindow());
                return 0;
            }
            catch (Exception e)
            {
                if (!silent) MessageBox.Show(e.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }

        /// The one chosen in the app already installed, or the one of Windows.
        static int Language()
        {
            foreach (string folder in new[] { Target, OldFolder })
                try { return Config.Load(Path.Combine(folder, "config.ini")).Language; }
                catch (IOException) { }
                catch (FormatException) { }
                catch (UnauthorizedAccessException) { }
            return Say.Windows;
        }

        public static void Install()
        {
            string old = LinkedFolder() ?? (Directory.Exists(OldFolder) ? OldFolder : null);
            CloseApp(); // saves the history first
            CopyFiles(Target, old);
            Link(Environment.SpecialFolder.Startup);
            Link(Environment.SpecialFolder.Programs);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegistryKeyPath))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", About.Version);
                k.SetValue("Publisher", "riyukixx");
                k.SetValue("DisplayIcon", Path.Combine(Target, Exe));
                k.SetValue("InstallLocation", Target);
                k.SetValue("UninstallString", "\"" + Path.Combine(Target, Remover) + "\" --remover");
                k.SetValue("QuietUninstallString", "\"" + Path.Combine(Target, Remover) + "\" --remover --silencioso");
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
            RemoveOld(); // before the app starts writing
            Process.Start(new ProcessStartInfo(Path.Combine(Target, Exe)) { WorkingDirectory = Target });
        }

        static void RemoveOld()
        {
            try
            {
                File.Delete(LinkPath(Environment.SpecialFolder.Startup, OldName));
                File.Delete(LinkPath(Environment.SpecialFolder.Programs, OldName));
                Registry.CurrentUser.DeleteSubKey(OldRegistryKeyPath, false);
                RemoveOldFiles(OldFolder, Target);
            }
            catch (IOException) { } // what stays behind does no harm
            catch (UnauthorizedAccessException) { }
        }

        /// Only our own files, by name; the settings and the history only if the new folder has the very same.
        static void RemoveOldFiles(string folder, string target)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string name in new[] { "lamzu-auto.exe", "lamzu-auto.log", Remover }) File.Delete(Path.Combine(folder, name));
            foreach (string name in Data) if (Same(Path.Combine(folder, name), Path.Combine(target, name))) File.Delete(Path.Combine(folder, name));
            if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
        }

        static bool Same(string a, string b)
        {
            return File.Exists(a) && File.Exists(b) && Convert.ToBase64String(File.ReadAllBytes(a)) == Convert.ToBase64String(File.ReadAllBytes(b));
        }

        /// The settings and the history already there are kept. On the first installation they come from the
        /// copy that used to start with Windows, if there is one.
        static void CopyFiles(string target, string old)
        {
            Directory.CreateDirectory(target);
            string config = Path.Combine(target, "config.ini"), history = Path.Combine(target, "bateria.csv");
            if (!File.Exists(config))
            {
                string from = old == null ? null : OldConfig(old);
                if (from != null) File.Copy(from, config);
                else Extract("config.ini", config);
            }
            if (!File.Exists(history) && old != null && File.Exists(Path.Combine(old, "bateria.csv"))) File.Copy(Path.Combine(old, "bateria.csv"), history);
            Extract(Exe, Path.Combine(target, Exe));
            string remover = Path.Combine(target, Remover);
            if (!Application.ExecutablePath.Equals(remover, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, remover, true);
        }

        static string OldConfig(string folder)
        {
            string beside = Path.Combine(folder, "config.ini");
            if (File.Exists(beside)) return beside;
            for (DirectoryInfo d = new DirectoryInfo(folder); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "_shared", "config.ini");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        static void Extract(string resource, string path)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (FileStream f = File.Create(path)) s.CopyTo(f);
        }

        static void CloseApp()
        {
            CloseApp("mousenap", "MouseNap.Quit");
            CloseApp("lamzu-auto", "LamzuAuto.Quit");
        }

        static void CloseApp(string process, string signal)
        {
            if (Process.GetProcessesByName(process).Length == 0) return;
            try { using (EventWaitHandle quit = EventWaitHandle.OpenExisting(signal)) quit.Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            for (int i = 0; i < 30; i++)
            {
                if (Process.GetProcessesByName(process).Length == 0) return;
                Thread.Sleep(500);
            }
            throw new InvalidOperationException(Say.It("O MouseNap está aberto. Clique com o botão direito no ícone dele, perto do relógio, escolha Sair e tente de novo.", "MouseNap is open. Right-click its icon near the clock, choose Exit and try again."));
        }

        static string LinkPath(Environment.SpecialFolder folder, string name) { return Path.Combine(Environment.GetFolderPath(folder), name + ".lnk"); }

        static object Shortcut(Environment.SpecialFolder folder, string name)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            return t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, Activator.CreateInstance(t), new object[] { LinkPath(folder, name) });
        }

        static void Link(Environment.SpecialFolder folder)
        {
            object s = Shortcut(folder, AppName);
            s.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { Path.Combine(Target, Exe) });
            s.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { Target });
            s.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        }

        /// Folder of the copy that starts with Windows today, if it is another one.
        static string LinkedFolder()
        {
            if (!File.Exists(LinkPath(Environment.SpecialFolder.Startup, OldName))) return null;
            object s = Shortcut(Environment.SpecialFolder.Startup, OldName);
            string exe = s.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, s, null) as string;
            if (string.IsNullOrEmpty(exe)) return null;
            string folder = Path.GetDirectoryName(exe);
            return folder.Equals(Target, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(folder) ? null : folder;
        }

        static int Uninstall(bool silent)
        {
            bool all = false;
            if (!silent)
            {
                if (MessageBox.Show(Say.It("Remover o MouseNap deste computador?", "Remove MouseNap from this computer?"), AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 2;
                all = MessageBox.Show(Say.It("Apagar também as escolhas dos jogos e o histórico da bateria?\n\nEscolha Não se pretende instalar de novo.", "Also delete the game choices and the battery history?\n\nChoose No if you plan to install it again."), AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            }
            CloseApp();
            File.Delete(LinkPath(Environment.SpecialFolder.Startup, AppName));
            File.Delete(LinkPath(Environment.SpecialFolder.Programs, AppName));
            Registry.CurrentUser.DeleteSubKey(RegistryKeyPath, false);
            // only our own files, by name
            File.Delete(Path.Combine(Target, Exe));
            File.Delete(Path.Combine(Target, "mousenap.log"));
            if (all)
            {
                File.Delete(Path.Combine(Target, "config.ini"));
                File.Delete(Path.Combine(Target, "bateria.csv"));
            }
            if (!silent) MessageBox.Show(Say.It("MouseNap removido.", "MouseNap removed."), AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            // a running program cannot delete itself; rmdir only works if the folder is empty
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Path.Combine(Target, Remover) + "\" & rmdir \"" + Target + "\"")
                { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
    }

    class SetupWindow : Form
    {
        readonly SoftButton install;
        string status = "";

        public SetupWindow()
        {
            Text = Say.It("Instalar o MouseNap", "Install MouseNap");
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(480, 270);
            BackColor = Look.Back;
            DoubleBuffered = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            install = new SoftButton { Text = Say.It("Instalar", "Install") };
            install.SetBounds(480 - 24 - 140, 270 - 20 - 36, 140, 36);
            install.On = true;
            install.Click += delegate { Run(); };
            Controls.Add(install);
        }

        void Run()
        {
            install.Enabled = false;
            status = Say.It("Instalando...", "Installing...");
            Refresh();
            try
            {
                Setup.Install();
                Close();
            }
            catch (Exception e)
            {
                status = "";
                install.Enabled = true;
                Invalidate();
                MessageBox.Show(this, e.Message, "MouseNap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (Bitmap b = MouseIcon.Draw(72, Look.Tray)) g.DrawImageUnscaled(b, 20, 24);
            Look.Write(g, "MouseNap", Look.Big, Look.Ink, 106, 24);
            Look.Write(g, Say.It("Para o mouse LAMZU Maya X", "For the LAMZU Maya X mouse"), Look.Body, Look.Soft, 108, 66);
            string text = Say.It("Deixa o mouse no desempenho máximo só enquanto você joga e mostra quanto a bateria dura.\n\n", "Keeps the mouse at maximum performance only while you play, and shows how long the battery lasts.\n\n")
                + Say.It("Ele abre junto com o Windows e fica perto do relógio. Para remover, use Configurações > Aplicativos.", "It starts with Windows and stays near the clock. To remove it, use Settings > Apps.");
            TextRenderer.DrawText(g, text, Look.Body, new Rectangle(24, 112, 432, 90), Look.Ink, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            Look.Write(g, status, Look.Body, Look.Soft, 24, 224);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Look.DarkTitle(Handle);
        }
    }
}
