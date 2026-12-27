using System;
using System.Drawing;
using System.Windows.Forms;

class AttachTestWindow
{
    [STAThread]
    static void Main(string[] args)
    {
        string title = args.Length > 0 ? args[0] : "墨行窗口依附测试";
        int x = args.Length > 1 ? Int32.Parse(args[1]) : 180;
        int y = args.Length > 2 ? Int32.Parse(args[2]) : 140;
        using (Form form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(x, y),
            ClientSize = new Size(700, 480)
        })
        {
            Application.Run(form);
        }
    }
}
