using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GreekFlow
{
    public class StatusOverlay : Form
    {
        private System.Windows.Forms.Timer _holdTimer;
        private System.Windows.Forms.Timer _fadeTimer;

        private bool _currentState = true;
        private const string APP_NAME = "GreekFlow:";
        private const double MAX_OPACITY = 0.92;

        public StatusOverlay()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(195, 44);
            this.BackColor = Color.FromArgb(32, 32, 36); // Σκούρο γκρι
            this.DoubleBuffered = true; // Αποτρέπει το flickering

            ApplyRoundedCorners(14);

            _holdTimer = new System.Windows.Forms.Timer();
            _holdTimer.Interval = 2000; // 2 δευτερόλεπτα αναμονή
            _holdTimer.Tick += (s, e) =>
            {
                _holdTimer.Stop();
                _fadeTimer.Start();
            };

            _fadeTimer = new System.Windows.Forms.Timer();
            _fadeTimer.Interval = 30; // Μετρίως αργό fade out
            _fadeTimer.Tick += (s, e) =>
            {
                if (this.Opacity > 0.04)
                {
                    this.Opacity -= 0.04;
                }
                else
                {
                    _fadeTimer.Stop();
                    this.Hide();
                    this.Opacity = MAX_OPACITY;
                }
            };
        }

        // Στρογγυλεμένες γωνίες (καλείται 1 φορά)
        private void ApplyRoundedCorners(int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(this.Width - d, 0, d, d, 270, 90);
            path.AddArc(this.Width - d, this.Height - d, d, d, 0, 90);
            path.AddArc(0, this.Height - d, d, d, 90, 90);
            path.CloseFigure();
            this.Region = new Region(path);
        }

        // Εμποδίζει το παράθυρο να κλέψει το focus όταν εμφανίζεται
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // ΜΟΝΟ WS_EX_NOACTIVATE (WS_EX_TRANSPARENT χαλάει το Opacity)
                return cp;
            }
        }

        // Ζωγραφίζουμε καθαρά το κείμενο απευθείας πάνω στο γκρι πλαίσιο
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (Font font = new Font("Segoe UI", 11, FontStyle.Bold))
            using (Brush nameBrush = new SolidBrush(Color.WhiteSmoke))
            using (Brush statusBrush = new SolidBrush(_currentState ? Color.Cyan : Color.Orange))
            {
                // Ζωγραφίζουμε το "GreekFlow:"
                e.Graphics.DrawString(APP_NAME, font, nameBrush, new PointF(16, 11));

                // Ζωγραφίζουμε δίπλα το "ON" ή "OFF"
                string statusText = _currentState ? "ON" : "OFF";
                e.Graphics.DrawString(statusText, font, statusBrush, new PointF(118, 11));
            }
        }

        public void ShowStatus(bool isEnabled)
        {
            _holdTimer.Stop();
            _fadeTimer.Stop();

            _currentState = isEnabled;
            this.Location = new Point(25, 25); // Πάνω αριστερά
            this.Opacity = MAX_OPACITY;

            this.Invalidate(); // Αναγκάζει το παράθυρο να ξαναζωγραφίσει το νέο κείμενο (ON/OFF)
            this.Show();
            _holdTimer.Start();
        }
    }
}
