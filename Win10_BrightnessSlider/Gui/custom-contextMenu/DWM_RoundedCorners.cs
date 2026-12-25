using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;


public static class DWM_RoundedCorners
{
    static DWM_RoundedCorners() { }

    /// <summary>
    /// uses dllimport DwmSetWindowAttribute
    /// </summary>
    public static void ApplyRoundCorners(this Control control , bool Round =true)
    {
        //ContextMenuStrip notifyIconMenu = new ContextMenuStrip();
        var attribute = DWM_windowAttribute.DWMWA_WINDOW_CORNER_PREFERENCE;
        var preference = DWM_windowCornerPreference.DWMWCP_ROUND;

        if (!Round)
            preference = DWM_windowCornerPreference.DWMWCP_DONOTROUND;

        DwmSetWindowAttribute(control.Handle, attribute, ref preference, sizeof(uint));
    }

    /// <summary>
    /// Enables native Windows 11 Acrylic translucent backdrop using DwmExtendFrameIntoClientArea
    /// + DWMWA_SYSTEMBACKDROP_TYPE (DWMSBT_TRANSIENTWINDOW).
    /// </summary>
    public static bool ApplyAcrylicBackdrop(this Form form, bool isDarkMode, System.Drawing.Color tintColor)
    {
        try
        {
            // DWMWA_SYSTEMBACKDROP_TYPE (38) requires Windows 11 22H2 (build 22621+)
            if (Environment.OSVersion.Version.Build < 22621)
                return false;

            var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            DwmExtendFrameIntoClientArea(form.Handle, ref margins);

            int dark = isDarkMode ? 1 : 0;
            DwmSetWindowAttributeInt(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int backdropType = DWMSBT_TRANSIENTWINDOW;
            int hr = DwmSetWindowAttributeInt(form.Handle, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
            return hr == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// apply to  RoundedCorners to ContextMenuStrip and its 1st level Dropdown.
    /// </summary>
    public static void ApplyRoundCorners_toContextMenuStrip(ContextMenuStrip ctxMenuStrip)
    {
        //var submenu = new ToolStripMenuItem("submenu");
        //ctxMenuStrip.Items.Add(submenu);
        //var submenuItem1 = new ToolStripMenuItem("submenu1");
        //submenu.DropDownItems.Add(submenuItem1);

        ApplyRoundCorners(ctxMenuStrip);
        //ApplyRoundCorners(submenu.DropDown);

        foreach (var item in ctxMenuStrip.Items)
        {
            if ((item as ToolStripMenuItem) == null)
                continue;

            var tsmi = (ToolStripMenuItem)item;
            if (tsmi.DropDown.Items.Count <= 0)
                continue;

            ApplyRoundCorners(tsmi.DropDown);


        }

    }


    #region dllimport and enums

    // The enum flag for DwmSetWindowAttribute's second parameter, which tells the function what attribute to set.
    public enum DWM_windowAttribute
    {
        DWMWA_WINDOW_CORNER_PREFERENCE = 33
    }

    // The DWM_WINDOW_CORNER_PREFERENCE enum for DwmSetWindowAttribute's third parameter, which tells the function
    // what value of the enum to set.
    public enum DWM_windowCornerPreference
    {
        DWMWCP_DEFAULT = 0,
        DWMWCP_DONOTROUND = 1,
        DWMWCP_ROUND = 2,
        DWMWCP_ROUNDSMALL = 3
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMSBT_TRANSIENTWINDOW = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

    [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static extern int DwmSetWindowAttributeInt(
        IntPtr hwnd,
        int dwAttribute,
        ref int pvAttribute,
        int cbAttribute);

    private enum AccentState
    {
        ACCENT_DISABLED = 0,
        ACCENT_ENABLE_GRADIENT = 1,
        ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
        ACCENT_ENABLE_BLURBEHIND = 3,
        ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    private enum WindowCompositionAttribute
    {
        WCA_ACCENT_POLICY = 19
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public WindowCompositionAttribute Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern long DwmSetWindowAttribute(
        IntPtr hwnd,
        DWM_windowAttribute attribute,
        ref DWM_windowCornerPreference pvAttribute,
        uint cbAttribute);

    #endregion


}

