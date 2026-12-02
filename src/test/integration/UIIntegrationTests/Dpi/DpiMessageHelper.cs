// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.UITests.Dpi;

internal static class DpiMessageHelper
{
    public static void TriggerDpiMessage(MessageId message, Control control, int newDpi)
    {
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
            SIZE suggestedSize = new()
            {
                cx = control.Width,
                cy = control.Height
            };

            nint result = PInvokeCore.SendMessage(control, PInvokeCore.WM_GETDPISCALEDSIZE, wParam, ref suggestedSize);
            if (result == 0)
            {
                double factor = newDpi / (double)control.DeviceDpi;
                suggestedSize = new SIZE
                {
                    cx = (int)Math.Round(control.Width * factor),
                    cy = (int)Math.Round(control.Height * factor)
                };
            }

            RECT suggestedRect = new(0, 0, suggestedSize.cx, suggestedSize.cy);
            return PInvokeCore.SendMessage(control, message, wParam, ref suggestedRect);
        }
    }
}
