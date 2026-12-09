using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace InkwellSetup
{
    internal sealed class SetupForm : Form
    {
        private static readonly Color Bg = Color.FromArgb(18, 18, 21);
        private static readonly Color Bar = Color.FromArgb(27, 27, 32);
        private static readonly Color Border = Color.FromArgb(46, 46, 55);
        private static readonly Color Fg = Color.FromArgb(224, 224, 234);
        private static readonly Color Muted = Color.FromArgb(136, 136, 154);
        private static readonly Color Accent = Color.FromArgb(139, 123, 255);
        private static readonly Color AccentText = Color.FromArgb(20, 20, 28);
        private static readonly Color Error = Color.FromArgb(255, 120, 120);

        private readonly string installDir;
        private readonly CheckBox chkDesktop;
        private readonly CheckBox chkLaunch;
        private readonly Button btnInstall;
        private readonly Button btnClose;
        private readonly Label lblStatus;

        public SetupForm(string[] args)
        {
            installDir = DefaultInstallDir();
            foreach (string a in args)
            {
                if (a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase))
                {
                    string raw = a.Substring(5).Trim().Trim('"');
                    if (raw.Length > 0)
                    {
                        try { installDir = Path.GetFullPath(raw); }
                        catch { }
                    }
                }
            }

            Text = "Inkwell Setup";
            ClientSize = new Size(492, 372);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            Label title = NewLabel("Inkwell", 32, 24, 27f, FontStyle.Bold, Fg);
            title.AutoSize = true;

            Label subtitle = NewLabel("A quiet, dark editor for your notes.", 34, 70, 10f, FontStyle.Regular, Muted);
            subtitle.AutoSize = true;

            Panel rule = new Panel();
            rule.Location = new Point(32, 108);
            rule.Size = new Size(428, 1);
            rule.BackColor = Border;
            Controls.Add(rule);

            Label where = NewLabel("Install for this user — no administrator needed.", 32, 126,
                9f, FontStyle.Regular, Muted);
            where.AutoSize = true;

            Label path = NewLabel(installDir, 32, 148, 9f, FontStyle.Regular, Fg);
            path.AutoSize = false;
            path.Size = new Size(428, 34);
            path.AutoEllipsis = true;

            chkDesktop = NewCheck("Create a desktop shortcut", 32, 196, true);
            chkLaunch = NewCheck("Launch Inkwell after installing", 32, 224, true);

            lblStatus = NewLabel("", 32, 262, 9f, FontStyle.Regular, Muted);
            lblStatus.AutoSize = false;
            lblStatus.Size = new Size(428, 34);
            lblStatus.Text = "Your notes are stored separately in %APPDATA%\\Inkwell.";
            lblStatus.ForeColor = Muted;

            btnInstall = new Button();
            btnInstall.Text = "Install";
            btnInstall.Font = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
            btnInstall.FlatStyle = FlatStyle.Flat;
            btnInstall.FlatAppearance.BorderSize = 0;
            btnInstall.FlatAppearance.MouseOverBackColor = Color.FromArgb(160, 146, 255);
            btnInstall.FlatAppearance.MouseDownBackColor = Color.FromArgb(116, 101, 232);
            btnInstall.BackColor = Accent;
            btnInstall.ForeColor = AccentText;
            btnInstall.Cursor = Cursors.Hand;
            btnInstall.Location = new Point(32, 310);
            btnInstall.Size = new Size(148, 40);
            btnInstall.Click += delegate { Install(); };
            Controls.Add(btnInstall);

            btnClose = new Button();
            btnClose.Text = "Cancel";
            btnClose.Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 1;
            btnClose.FlatAppearance.BorderColor = Border;
            btnClose.FlatAppearance.MouseOverBackColor = Bar;
            btnClose.FlatAppearance.MouseDownBackColor = Color.FromArgb(40, 40, 48);
            btnClose.BackColor = Bg;
            btnClose.ForeColor = Fg;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Location = new Point(370, 310);
            btnClose.Size = new Size(90, 40);
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            AcceptButton = btnInstall;
            CancelButton = btnClose;
        }

        private static string DefaultInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Inkwell");
        }

        private Label NewLabel(string text, int x, int y, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = color;
            l.BackColor = Bg;
            l.Location = new Point(x, y);
            Controls.Add(l);
            return l;
        }

        private CheckBox NewCheck(string text, int x, int y, bool value)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Checked = value;
            c.AutoSize = true;
            c.Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            c.ForeColor = Fg;
            c.BackColor = Bg;
            c.FlatStyle = FlatStyle.Flat;
            c.Location = new Point(x, y);
            Controls.Add(c);
            return c;
        }

        private void Install()
        {
            btnInstall.Enabled = false;
            btnClose.Enabled = false;
            Cursor = Cursors.WaitCursor;
            string target = Path.Combine(installDir, "Inkwell.exe");

            try
            {
                lblStatus.ForeColor = Muted;
                lblStatus.Text = "Closing any open copy of Inkwell…";
                Application.DoEvents();
                CloseRunningCopies();

                lblStatus.Text = "Copying Inkwell…";
                Application.DoEvents();
                Directory.CreateDirectory(installDir);

                string temp = target + ".new";
                using (Stream payload = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("Inkwell.exe"))
                {
                    if (payload == null)
                        throw new InvalidOperationException("The installer payload is missing.");

                    using (FileStream fs = new FileStream(temp, FileMode.Create,
                        FileAccess.Write, FileShare.None))
                    {
                        payload.CopyTo(fs);
                    }
                }

                File.Copy(temp, target, true);
                try { File.Delete(temp); } catch { }

                // Keep a clean copy so Reset icon can always restore the app.
                try { File.Copy(target, target + ".orig", true); } catch { }

                lblStatus.Text = "Creating shortcuts…";
                Application.DoEvents();
                CreateShortcuts(target);

                lblStatus.Text = "Registering Inkwell with Windows…";
                Application.DoEvents();
                RunQuiet(target, "--register");

                RegisterUninstall(target);

                // If this user had a custom icon, let the app stamp it onto the
                // freshly installed exe on the next launch.
                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inkwell");
                try { File.Delete(Path.Combine(appData, "icon.applied")); } catch { }

                lblStatus.ForeColor = Accent;
                lblStatus.Text = "Installed. " + (chkLaunch.Checked ? "Starting Inkwell…" : "");
                Application.DoEvents();

                if (chkLaunch.Checked)
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(target);
                        psi.WorkingDirectory = installDir;
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch { }
                }

                MessageBox.Show(
                    "Inkwell is installed.\n\n" +
                    "Open it from the Start menu" +
                    (chkDesktop.Checked ? ", the desktop shortcut" : "") +
                    ", or by opening a text file.\n\n" +
                    "You can make it the default editor any time from Settings.",
                    "Inkwell Setup", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Error;
                lblStatus.Text = "Install failed.";
                MessageBox.Show(
                    "Could not install Inkwell.\n\n" + ex.Message,
                    "Inkwell Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                btnInstall.Enabled = true;
                btnClose.Enabled = true;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private static void CloseRunningCopies()
        {
            int self = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("Inkwell"))
            {
                if (p.Id == self) continue;
                try
                {
                    p.CloseMainWindow();
                    if (!p.WaitForExit(3000)) p.Kill();
                }
                catch { }
            }
        }

        private void CreateShortcuts(string target)
        {
            string icon = target + ",0";
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            CreateShortcut(Path.Combine(programs, "Inkwell.lnk"), target, icon, installDir);

            if (chkDesktop.Checked)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktop, "Inkwell.lnk"), target, icon, installDir);
            }
        }

        private static void CreateShortcut(string path, string target, string icon, string workdir)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;

            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod,
                null, shell, new object[] { path });
            Type sct = sc.GetType();

            sct.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            sct.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workdir });
            sct.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { icon });
            sct.InvokeMember("Description", BindingFlags.SetProperty, null, sc,
                new object[] { "A quiet, dark editor for your notes" });
            sct.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private static void RunQuiet(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                using (Process p = Process.Start(psi))
                    p.WaitForExit(10000);
            }
            catch { }
        }

        private void RegisterUninstall(string target)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Inkwell"))
            {
                k.SetValue("DisplayName", "Inkwell");
                k.SetValue("DisplayVersion", "1.1.0");
                k.SetValue("Publisher", "Inkwell");
                k.SetValue("DisplayIcon", target + ",0");
                k.SetValue("InstallLocation", installDir);
                k.SetValue("UninstallString", "\"" + target + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + target + "\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                long size = 0;
                try { size = new FileInfo(target).Length / 1024; } catch { }
                k.SetValue("EstimatedSize", (int)size, RegistryValueKind.DWord);
            }

            using (RegistryKey ap = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\App Paths\Inkwell.exe"))
            {
                ap.SetValue("", target);
                ap.SetValue("Path", installDir);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                try
                {
                    string log = Path.Combine(Path.GetTempPath(), "InkwellSetup.log");
                    File.AppendAllText(log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                        "  " + e.Exception + Environment.NewLine);
                }
                catch { }

                MessageBox.Show("Inkwell Setup hit a problem:\n\n" + e.Exception.Message,
                    "Inkwell Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            Application.Run(new SetupForm(args));
        }
    }
}
