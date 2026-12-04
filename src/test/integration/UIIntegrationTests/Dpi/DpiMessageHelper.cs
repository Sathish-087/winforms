// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.UITests.Dpi;

internal static class DpiMessageHelper
{
    public static void TriggerDpiMessage(MessageId message, Control control, int newDpi)
    {
        double factor = newDpi / (double)control.DeviceDpi;
        WPARAM wParam = WPARAM.MAKEWPARAM(newDpi, newDpi);

        _ = (uint)message switch
        {
            PInvokeCore.WM_DPICHANGED => SendWmDpiChangedMessage(message),
            PInvokeCore.WM_DPICHANGED_BEFOREPARENT => PInvokeCore.SendMessage(control, message, wParam),
            PInvokeCore.WM_DPICHANGED_AFTERPARENT => PInvokeCore.SendMessage(control, message),
            _ => throw new NotImplementedException()
        };

        nint SendWmDpiChangedMessage(MessageId message)
        {
            int width = (int)Math.Round(control.Width * factor);
            int height = (int)Math.Round(control.Height * factor);
            SIZE suggestedSize = default;

            bool windowDpiMatchesControl = (int)PInvoke.GetDpiForWindow(control) == control.DeviceDpi;
            if (windowDpiMatchesControl
                && (int)PInvokeCore.SendMessage(control, PInvokeCore.WM_GETDPISCALEDSIZE, wParam, ref suggestedSize) != 0)
            {
                width = suggestedSize.cx;
                height = suggestedSize.cy;
            }

            RECT suggestedRect = new(
                control.Left,
                control.Top,
                control.Left + width,
                control.Top + height);

            return PInvokeCore.SendMessage(control, message, wParam, ref suggestedRect);
        }
    }
}
