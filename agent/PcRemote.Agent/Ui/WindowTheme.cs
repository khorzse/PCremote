using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PcRemote.Agent.Ui;

public static class WindowTheme
{
    public static readonly Color Accent = ColorTranslator.FromHtml("#006A6A");

    public sealed record Palette(Color Back, Color Fore, Color Field, Color AccentText);

    public static readonly Palette Light = new(Color.FromArgb(249, 249, 249), Color.FromArgb(28, 28, 28), Color.White, Accent);
    public static readonly Palette Dark = new(Color.FromArgb(32, 32, 32), Color.FromArgb(240, 240, 240), Color.FromArgb(43, 43, 43), ColorTranslator.FromHtml("#70D7D6"));

    public static bool IsDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
    }

    public static void Attach(Form form)
    {
        form.Icon = AppIcons.App;
        Apply(form);
        UserPreferenceChangedEventHandler handler = (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && form.IsHandleCreated) form.BeginInvoke(() => Apply(form));
        };
        SystemEvents.UserPreferenceChanged += handler;
        form.FormClosed += (_, _) => SystemEvents.UserPreferenceChanged -= handler;
        form.HandleCreated += (_, _) => SetDarkTitleBar(form, IsDark());
    }

    public static void Apply(Form form)
    {
        bool dark = IsDark();
        var p = dark ? Dark : Light;
        form.BackColor = p.Back;
        form.ForeColor = p.Fore;
        Paint(form.Controls, p);
        if (form.IsHandleCreated) SetDarkTitleBar(form, dark);
        form.Invalidate(true);
    }

    private static void Paint(Control.ControlCollection controls, Palette p)
    {
        foreach (Control c in controls)
        {
            switch (c)
            {
                case Button b:
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderSize = 0;
                    b.BackColor = Accent;
                    b.ForeColor = Color.White;
                    b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Accent, 0.2f);
                    b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(Accent, 0.1f);
                    b.Padding = new Padding(10, 4, 10, 4);
                    break;
                case ListView l:
                    l.BackColor = p.Field;
                    l.ForeColor = p.Fore;
                    break;
                case Label lbl when Equals(lbl.Tag, "heading"):
                    lbl.ForeColor = p.AccentText;
                    break;
                case PictureBox:
                    break;
                default:
                    c.BackColor = p.Back;
                    c.ForeColor = p.Fore;
                    break;
            }
            if (c.HasChildren) Paint(c.Controls, p);
        }
    }

    // A címsor sötét módját a DWM 20-as attribútumával kérjük. Ha a Windows nem támogatja, a hívás sikertelensége
    // ártalmatlan, a címsor világos marad.
    private static void SetDarkTitleBar(Form form, bool dark)
    {
        int value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(form.Handle, 20, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
