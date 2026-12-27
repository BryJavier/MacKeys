// The "which layout?" window shown when MacKeys starts.
using System.Drawing;
using System.Windows.Forms;

namespace MacKeys
{
    // Result: Yes = Mac layout, No = Windows layout, Cancel = closed without choosing.
    internal class Chooser : Form
    {
        private readonly CheckBox ask = new CheckBox();

        public bool AskAtStartup { get { return ask.Checked; } }

        public Chooser()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96); // positions below are for 100% scaling
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "MacKeys";
            ClientSize = new Size(460, 220);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true; // don't get buried under other startup programs
            KeyPreview = true;
            Font = new Font("Segoe UI", 10);

            Label question = new Label();
            question.Text = "Which keyboard layout do you want to use?";
            question.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            question.TextAlign = ContentAlignment.MiddleCenter;
            question.SetBounds(10, 14, 440, 30);

            Button mac = Choice("&Mac\nAlt works as Command", DialogResult.Yes, 20);
            Button windows = Choice("&Windows\nNormal keyboard", DialogResult.No, 236);

            ask.Text = "Ask me every time I start my laptop";
            ask.Checked = true;
            ask.SetBounds(20, 152, 420, 26);

            Label hint = new Label();
            hint.Text = "Switch any time with Ctrl + Alt + Esc.";
            hint.ForeColor = SystemColors.GrayText;
            hint.SetBounds(17, 184, 420, 24);

            Controls.AddRange(new Control[] { question, mac, windows, ask, hint });
            AcceptButton = mac;

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            };
            Shown += delegate { Activate(); mac.Focus(); };

            ResumeLayout(false);
            PerformLayout();
        }

        private static Button Choice(string text, DialogResult result, int left)
        {
            Button button = new Button();
            button.Text = text;
            button.DialogResult = result;
            button.SetBounds(left, 58, 204, 80);
            return button;
        }
    }
}
