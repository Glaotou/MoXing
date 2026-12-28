using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;

partial class Strip
{
    [StructLayout(LayoutKind.Sequential)]
    struct AttachRect
    {
        public int Left, Top, Right, Bottom;
    }

    delegate bool EnumAttachWindow(IntPtr hwnd, IntPtr state);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumAttachWindow callback, IntPtr state);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out AttachRect bounds);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int length);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    const int AttachExStyle = -20;
    const int AttachToolWindow = 0x80;
    const int AttachNoActivate = 0x08000000;
    const int AttachCloakedAttribute = 14;
    static readonly uint AttachSelfProcess = (uint)Process.GetCurrentProcess().Id;
    static readonly HashSet<string> AttachShellClasses = new HashSet<string>(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow", "ApplicationManager_DesktopShellWindow"
    };

    sealed class AttachTarget
    {
        public IntPtr Handle;
        public uint ProcessId;
        public string Path = "";
        public string ClassName = "";
        public string Title = "";

        public override string ToString()
        {
            string program = "";
            try { program = System.IO.Path.GetFileName(Path); } catch { }
            if (String.IsNullOrEmpty(program)) program = "窗口";
            return String.IsNullOrEmpty(Title) ? program : program + "    ·    " + Title;
        }
    }

    AttachTarget attachTarget;
    readonly Timer attachTimer = new Timer { Interval = 16 };
    readonly HashSet<IntPtr> attachSiblings = new HashSet<IntPtr>();
    Point attachOffset = new Point(16, 45);
    bool attachAvailable;
    bool attachAutoHidden;
    bool attachUserHidden;
    bool attachDraggingSelf;
    bool attachRestoring;
    bool attachStarted;
    bool attachFirstPlacement;
    DateTime attachNextScan = DateTime.MinValue;
    DateTime attachNextAudit = DateTime.MinValue;

    protected override bool ShowWithoutActivation
    {
        get { return attachRestoring; }
    }

    void InitAttach()
    {
        attachTimer.Tick += delegate { FollowAttach(); };
        MouseDown += delegate(object sender, MouseEventArgs e)
        {
            if (attachTarget != null && e.Button == MouseButtons.Left) attachDraggingSelf = true;
        };
        MouseUp += delegate
        {
            if (!attachDraggingSelf) return;
            attachDraggingSelf = false;
            RememberAttachOffset();
        };
        MouseCaptureChanged += delegate
        {
            if (!attachDraggingSelf || Capture) return;
            attachDraggingSelf = false;
            RememberAttachOffset();
        };

        XElement saved = db.Element("attach");
        if (saved == null) return;

        string path = (string)saved.Attribute("path");
        string kind = (string)saved.Attribute("kind");
        if (String.IsNullOrEmpty(path) || String.IsNullOrEmpty(kind)) return;

        int dx, dy;
        if (!Int32.TryParse((string)saved.Attribute("dx"), out dx)) dx = 16;
        if (!Int32.TryParse((string)saved.Attribute("dy"), out dy)) dy = 45;
        attachOffset = new Point(dx, dy);
        attachTarget = new AttachTarget
        {
            Path = path,
            ClassName = kind,
            Title = (string)saved.Attribute("title") ?? ""
        };

        Shown += delegate
        {
            if (attachTarget == null) return;
            attachStarted = true;
            attachNextScan = DateTime.MinValue;
            attachTimer.Start();
            FollowAttach();
        };
    }

    bool IsAttachCloaked(IntPtr hwnd)
    {
        int cloaked;
        return Environment.OSVersion.Version.Major >= 6
            && DwmGetWindowAttribute(hwnd, AttachCloakedAttribute, out cloaked, sizeof(int)) == 0
            && cloaked != 0;
    }

    static string AttachProcessPath(uint processId)
    {
        IntPtr process = OpenProcess(0x1000, false, processId);
        if (process != IntPtr.Zero)
        {
            try
            {
                int length = 2048;
                StringBuilder name = new StringBuilder(length);
                if (QueryFullProcessImageName(process, 0, name, ref length)) return name.ToString();
            }
            finally { CloseHandle(process); }
        }
        try
        {
            using (Process item = Process.GetProcessById((int)processId))
                return item.ProcessName + ".exe";
        }
        catch { return ""; }
    }

    List<AttachTarget> AttachWindows()
    {
        List<AttachTarget> result = new List<AttachTarget>();
        EnumWindows(delegate(IntPtr hwnd, IntPtr state)
        {
            uint processId;
            GetWindowThreadProcessId(hwnd, out processId);
            if (processId == 0 || processId == AttachSelfProcess || !IsWindowVisible(hwnd)) return true;

            int style = GetWindowLong(hwnd, AttachExStyle);
            if ((style & AttachToolWindow) != 0 || (style & AttachNoActivate) != 0 || IsAttachCloaked(hwnd))
                return true;

            StringBuilder title = new StringBuilder(1024);
            if (GetWindowText(hwnd, title, title.Capacity) == 0 || title.Length == 0) return true;

            StringBuilder kind = new StringBuilder(256);
            GetClassName(hwnd, kind, kind.Capacity);
            string className = kind.ToString();
            if (AttachShellClasses.Contains(className)) return true;

            AttachRect bounds;
            if (!GetWindowRect(hwnd, out bounds) || bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top)
                return true;

            string path = AttachProcessPath(processId);
            if (String.IsNullOrEmpty(path)) return true;
            result.Add(new AttachTarget
            {
                Handle = hwnd,
                ProcessId = processId,
                Path = path,
                ClassName = className,
                Title = title.ToString()
            });
            return true;
        }, IntPtr.Zero);
        return result;
    }

    static bool SameAttachIdentity(AttachTarget left, AttachTarget right)
    {
        return left != null && right != null
            && String.Equals(left.Path, right.Path, StringComparison.OrdinalIgnoreCase)
            && String.Equals(left.ClassName, right.ClassName, StringComparison.Ordinal);
    }

    bool AttachWindowAvailable(IntPtr hwnd, out AttachRect bounds)
    {
        bounds = new AttachRect();
        return hwnd != IntPtr.Zero
            && IsWindowVisible(hwnd)
            && !IsIconic(hwnd)
            && !IsAttachCloaked(hwnd)
            && GetWindowRect(hwnd, out bounds);
    }

    void StoreAttach()
    {
        db.Elements("attach").Remove();
        if (attachTarget == null) return;
        db.Add(new XElement("attach",
            new XAttribute("path", attachTarget.Path ?? ""),
            new XAttribute("kind", attachTarget.ClassName ?? ""),
            new XAttribute("title", attachTarget.Title ?? ""),
            new XAttribute("dx", attachOffset.X),
            new XAttribute("dy", attachOffset.Y)));
    }

    void StartAttachTimer()
    {
        if (attachStarted) return;
        attachStarted = true;
        attachNextScan = DateTime.MinValue;
        attachTimer.Start();
    }

    void ChooseAttachTarget(AttachTarget selected)
    {
        if (selected == null) return;
        attachTarget = selected;
        attachTarget.Handle = selected.Handle;
        attachTarget.ProcessId = selected.ProcessId;
        attachAvailable = false;
        attachAutoHidden = false;
        attachUserHidden = false;
        attachDraggingSelf = false;
        attachFirstPlacement = true;
        attachSiblings.Clear();
        List<AttachTarget> windows = AttachWindows();
        foreach (AttachTarget candidate in windows)
            if (candidate.Handle != selected.Handle && SameAttachIdentity(candidate, attachTarget))
                attachSiblings.Add(candidate.Handle);

        attachNextScan = DateTime.MinValue;
        attachNextAudit = DateTime.UtcNow.AddMilliseconds(750);
        StoreAttach();
        Save();
        StartAttachTimer();
    }

    AttachTarget FindReopenedAttachTarget()
    {
        if (attachTarget == null) return null;
        List<AttachTarget> candidates = AttachWindows().Where(x => SameAttachIdentity(x, attachTarget)).ToList();
        attachSiblings.IntersectWith(candidates.Select(x => x.Handle));
        List<AttachTarget> fresh = candidates.Where(x => !attachSiblings.Contains(x.Handle)).ToList();
        AttachTarget exact = fresh.FirstOrDefault(x =>
            String.Equals(x.Title, attachTarget.Title, StringComparison.Ordinal));
        if (exact != null) return exact;
        if (fresh.Count == 1) return fresh[0];
        return null;
    }

    void RememberAttachOffset()
    {
        if (attachTarget == null || attachTarget.Handle == IntPtr.Zero) return;
        AttachRect bounds;
        if (!AttachWindowAvailable(attachTarget.Handle, out bounds)) return;
        Point next = new Point(Left + marginLeft + padLeft - bounds.Left, Top + marginTop + padTop - bounds.Top);
        if (next == attachOffset) return;
        attachOffset = next;
        StoreAttach();
        Save();
    }

    Point DefaultAttachOffset(AttachRect bounds)
    {
        int height = bounds.Bottom - bounds.Top;
        int contentHeight = Math.Max(1, Height - marginTop - marginBottom - padTop - padBottom);
        return new Point(16, Math.Max(12, height - contentHeight - 36));
    }

    void PlaceAttachWindow(IntPtr hwnd, AttachRect bounds)
    {
        Rectangle frame = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        if (attachFirstPlacement)
        {
            AttachRect current;
            if (GetWindowRect(Handle, out current)
                && frame.Contains(new Rectangle(current.Left + marginLeft + padLeft, current.Top + marginTop + padTop, ContentWidth, Math.Max(1, Height - marginTop - marginBottom - padTop - padBottom))))
                attachOffset = new Point(current.Left + marginLeft + padLeft - bounds.Left, current.Top + marginTop + padTop - bounds.Top);
            else
                attachOffset = DefaultAttachOffset(bounds);
            attachFirstPlacement = false;
            StoreAttach();
            Save();
        }

        Point point = new Point(bounds.Left + attachOffset.X - marginLeft - padLeft, bounds.Top + attachOffset.Y - marginTop - padTop);
        Rectangle wanted = new Rectangle(bounds.Left + attachOffset.X, bounds.Top + attachOffset.Y, ContentWidth, Math.Max(1, Height - marginTop - marginBottom - padTop - padBottom));
        if (!Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(wanted)))
        {
            Rectangle area = Screen.FromHandle(hwnd).WorkingArea;
            int contentX = Math.Max(area.Left, Math.Min(wanted.Left, area.Right - wanted.Width));
            int contentY = Math.Max(area.Top, Math.Min(wanted.Top, area.Bottom - wanted.Height));
            point = new Point(contentX - marginLeft - padLeft, contentY - marginTop - padTop);
        }
        if (Location != point) Location = point;
    }

    void AuditAttachSiblings(IntPtr hwnd)
    {
        DateTime now = DateTime.UtcNow;
        if (now < attachNextAudit) return;
        attachNextAudit = now.AddMilliseconds(750);

        List<AttachTarget> windows = AttachWindows();
        attachSiblings.Clear();
        AttachTarget current = null;
        foreach (AttachTarget item in windows)
        {
            if (item.Handle == hwnd) current = item;
            else if (SameAttachIdentity(item, attachTarget)) attachSiblings.Add(item.Handle);
        }
        if (current == null) return;

        attachTarget.ProcessId = current.ProcessId;
        attachTarget.Path = current.Path;
        attachTarget.ClassName = current.ClassName;
        if (!String.Equals(attachTarget.Title, current.Title, StringComparison.Ordinal))
        {
            attachTarget.Title = current.Title;
            StoreAttach();
        }
    }

    void HideAttachForMissingWindow()
    {
        attachAvailable = false;
        if (attachAutoHidden) return;
        attachAutoHidden = true;
        StoreAttach();
        Save();
        if (!Visible) return;
        Stop();
        Hide();
    }

    void FollowAttach()
    {
        if (attachTarget == null || IsDisposed || Disposing || !attachStarted) return;
        if (attachDraggingSelf || editing) return;

        IntPtr hwnd = attachTarget.Handle;
        uint processId = 0;
        if (hwnd != IntPtr.Zero)
        {
            GetWindowThreadProcessId(hwnd, out processId);
            if (processId == 0 || processId != attachTarget.ProcessId)
            {
                hwnd = IntPtr.Zero;
                attachTarget.Handle = IntPtr.Zero;
            }
        }

        if (hwnd == IntPtr.Zero)
        {
            if (DateTime.UtcNow < attachNextScan)
            {
                HideAttachForMissingWindow();
                return;
            }
            attachNextScan = DateTime.UtcNow.AddMilliseconds(300);
            AttachTarget reopened = FindReopenedAttachTarget();
            if (reopened == null)
            {
                HideAttachForMissingWindow();
                return;
            }
            attachTarget.Handle = reopened.Handle;
            attachTarget.ProcessId = reopened.ProcessId;
            attachTarget.Path = reopened.Path;
            attachTarget.ClassName = reopened.ClassName;
            attachTarget.Title = reopened.Title;
            attachFirstPlacement = false;
            hwnd = reopened.Handle;
            attachNextAudit = DateTime.UtcNow.AddMilliseconds(750);
            StoreAttach();
            Save();
        }

        AttachRect bounds;
        if (!AttachWindowAvailable(hwnd, out bounds))
        {
            HideAttachForMissingWindow();
            return;
        }

        attachAvailable = true;
        attachAutoHidden = false;
        PlaceAttachWindow(hwnd, bounds);
        AuditAttachSiblings(hwnd);

        if (!Visible && !attachUserHidden && !userAwayHidden)
        {
            attachRestoring = true;
            try
            {
                Show();
            }
            finally { attachRestoring = false; }
        }
    }

    void DetachAttach()
    {
        attachTimer.Stop();
        attachStarted = false;
        attachTarget = null;
        attachSiblings.Clear();
        attachAvailable = false;
        attachAutoHidden = false;
        attachUserHidden = false;
        attachDraggingSelf = false;
        attachFirstPlacement = false;
        userAwayHidden = false;
        mouseAwayHidden = false;
        StoreAttach();
        if (!Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(Bounds)))
            Location = Screen.PrimaryScreen.WorkingArea.Location;
        if (pass) Pass();
        Repaint();
        if (!Visible) Show();
        Activate();
        Save();
    }

}
