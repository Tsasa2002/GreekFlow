using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32; 
using System.Diagnostics;

// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026 (και ενημερώθηκε στις 22-12-2026 για την έκδοση 1.0.3)

namespace GreekFlow
{
    public class TrayManager : IDisposable
    {
        private readonly ToolStripMenuItem _toggleMenuItem;
        private readonly ToolStripMenuItem _startupMenuItem;
        private readonly NotifyIcon notifyIcon;
        private readonly Icon iconOn;
        private readonly Icon iconOff;

        public event Action? OnToggleRequested; // Ειδοποίηση του προγράμματος όταν ο χρήστης πατάει On/Off

        public TrayManager(bool initialState, string copyrightText)
        {
            // 1. Φόρτωση του app.ico από τα Embedded Resources (σε 64x64 για κρυστάλλινα παράθυρα)
            iconOn = LoadEmbeddedIcon();

            // 2. Δημιουργία ασπρόμαυρης & ημιδιαφανούς έκδοσης για το OFF
            iconOff = CreateDisabledIcon(iconOn);

            // 3. Αρχικοποίηση του NotifyIcon
            notifyIcon = new NotifyIcon
            {
                Icon = initialState ? iconOn : iconOff,
                Visible = true
            };

            ContextMenuStrip contextMenu = new ContextMenuStrip();

            _toggleMenuItem = new ToolStripMenuItem("Turn OFF", null, (s, e) =>
            {
                OnToggleRequested?.Invoke();
            });

            _startupMenuItem = new ToolStripMenuItem("Start with Windows", null, ToggleStartup)
            {
                Checked = IsStartupEnabled()
            };

            ToolStripMenuItem aboutMenuItem = new ToolStripMenuItem("About", null, (s, e) =>
            {
                string aboutText =
                    $"{copyrightText}\n\n" +
                    "GreekFlow is the fastest, 100% local (offline) Greeklish-to-Greek conversion tool. " +
                    "It runs entirely on your device with zero latency, zero cloud dependencies, and complete privacy—your keystrokes never leave your PC.\n\n" +
                    "Note on Accuracy:\n" +
                    "Because Greeklish lacks standardized grammar or spelling rules - and because GreekFlow operates purely through fast local phonetic matching without using heavy AI or cloud models—occasional conversion mistakes are natural. This intentional design guarantees instant response times and total data privacy.\n\n" +
                    "Thank you for your trust.";

                ShowCustomDialog("About GreekFlow", aboutText, iconOn);
            });

            ToolStripMenuItem customRulesMenu = new ToolStripMenuItem("Custom Rules");

            ToolStripMenuItem editExceptionsItem = new ToolStripMenuItem("Edit Custom Exceptions...", null, (s, e) =>
            {
                string path = Path.Combine(AppContext.BaseDirectory, "custom_exceptions.txt");
                Program.LoadCustomUserFiles(); // Βεβαιώνεται ότι υπάρχει το αρχείο
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
            });

            ToolStripMenuItem editMappingsItem = new ToolStripMenuItem("Edit Custom Mappings...", null, (s, e) =>
            {
                string path = Path.Combine(AppContext.BaseDirectory, "custom_map.txt");
                Program.LoadCustomUserFiles(); // Βεβαιώνεται ότι υπάρχει το αρχείο
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
            });

            ToolStripMenuItem reloadRulesItem = new ToolStripMenuItem("Reload Custom Rules", null, (s, e) =>
            {
                Program.LoadCustomUserFiles();
                ShowCustomDialog("Custom Rules Reloaded", "Your custom exceptions and character mappings have been reloaded successfully!", iconOn);
            });

            customRulesMenu.DropDownItems.Add(editExceptionsItem);
            customRulesMenu.DropDownItems.Add(editMappingsItem);
            customRulesMenu.DropDownItems.Add(new ToolStripSeparator());
            customRulesMenu.DropDownItems.Add(reloadRulesItem);


            ToolStripMenuItem exitMenuItem = new ToolStripMenuItem("Exit", null, (s, e) =>
            {
                Application.Exit();
            });

            contextMenu.Items.Add(_toggleMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(_startupMenuItem);
            contextMenu.Items.Add(customRulesMenu);
            contextMenu.Items.Add(aboutMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(exitMenuItem);

            notifyIcon.ContextMenuStrip = contextMenu;
            notifyIcon.DoubleClick += (s, e) => OnToggleRequested?.Invoke();

            UpdateStatus(initialState);
        }

        public void UpdateStatus(bool isEnabled)
        {
            if (isEnabled)
            {
                notifyIcon.Icon = iconOn;
                notifyIcon.Text = "GreekFlow : ON (Shift+Space)";
                _toggleMenuItem.Text = "Turn OFF";
            }
            else
            {
                notifyIcon.Icon = iconOff;
                notifyIcon.Text = "GreekFlow : OFF (Shift+Space)";
                _toggleMenuItem.Text = "Turn ON";
            }
        }

            public static void ShowCustomDialog(string title, string message, Icon? customIcon = null)
        {
            Icon dialogIcon = customIcon ?? LoadEmbeddedIcon();

            using Form dialogForm = new Form
            {
                Text = title,
                Icon = dialogIcon,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                TopMost = true
            };

            PictureBox logoBox = new PictureBox
            {
                Image = dialogIcon.ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(22, 24),
                Size = new Size(64, 64)
            };

            // Το AutoSize = true + MaximumSize υπολογίζει αυτόματα το ακριβές ύψος για κάθε οθόνη/DPI
            Label infoLabel = new Label
            {
                Text = message,
                Location = new Point(105, 22),
                AutoSize = true,
                MaximumSize = new Size(355, 0),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(30, 30, 35)
            };

            dialogForm.Controls.Add(logoBox);
            dialogForm.Controls.Add(infoLabel);

            int textBottom = infoLabel.Location.Y + infoLabel.PreferredHeight;
            int contentBottom = Math.Max(textBottom, logoBox.Bottom);

            Button okButton = new Button
            {
                Text = "OK",
                DialogResult = DialogResult.OK,
                Size = new Size(80, 28),
                Location = new Point(380, contentBottom + 20),
                Font = new Font("Segoe UI", 9.5f)
            };

            dialogForm.Controls.Add(okButton);
            dialogForm.ClientSize = new Size(482, okButton.Bottom + 18);
            dialogForm.AcceptButton = okButton;

            dialogForm.ShowDialog();
        }


        private static Icon LoadEmbeddedIcon()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using Stream? iconStream = assembly.GetManifestResourceStream("GreekFlow.app.ico");
            using Icon baseIcon = iconStream != null ? new Icon(iconStream) : SystemIcons.Application;
            return new Icon(baseIcon, new Size(64, 64));
        }

        private static Icon CreateDisabledIcon(Icon originalIcon)
        {
            using Bitmap source = originalIcon.ToBitmap();
            Bitmap grayBitmap = new Bitmap(source.Width, source.Height);

            using (Graphics g = Graphics.FromImage(grayBitmap))
            {
                ColorMatrix colorMatrix = new ColorMatrix(new float[][]
                {
                    new float[] { 0.30f, 0.30f, 0.30f, 0, 0 },
                    new float[] { 0.59f, 0.59f, 0.59f, 0, 0 },
                    new float[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                    new float[] { 0,     0,     0,     0.55f, 0 },
                    new float[] { 0,     0,     0,     0, 1 }
                });

                using ImageAttributes attributes = new ImageAttributes();
                attributes.SetColorMatrix(colorMatrix);

                g.DrawImage(
                    source,
                    new Rectangle(0, 0, source.Width, source.Height),
                    0, 0, source.Width, source.Height,
                    GraphicsUnit.Pixel,
                    attributes
                );
            }

            IntPtr hIcon = grayBitmap.GetHicon();
            Icon disabledIcon = (Icon)Icon.FromHandle(hIcon).Clone();
            DestroyIcon(hIcon);
            grayBitmap.Dispose();

            return disabledIcon;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private const string RUN_REGISTRY_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string APP_REGISTRY_NAME = "GreekFlow";

        private bool IsStartupEnabled()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY, false);
            return key?.GetValue(APP_REGISTRY_NAME) != null;
        }

        private void ToggleStartup(object? sender, EventArgs e)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY, true);
            if (key == null) return;

            if (_startupMenuItem.Checked)
            {
                key.DeleteValue(APP_REGISTRY_NAME, false);
                _startupMenuItem.Checked = false;
            }
            else
            {
                string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
                key.SetValue(APP_REGISTRY_NAME, $"\"{exePath}\"");
                _startupMenuItem.Checked = true;
            }
        }

        public void Dispose()
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            iconOn.Dispose();
            iconOff.Dispose();
        }
    }
}
