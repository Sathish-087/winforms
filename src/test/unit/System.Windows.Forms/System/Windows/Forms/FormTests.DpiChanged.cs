// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public partial class FormTests
{
    // DPI awareness is process wide and must be set before any window is created, so these tests
    // run in a child process (RemoteExecutor) and do not alter the test host's awareness mode.

    [WinFormsFact]
    public void Form_WmDpiChanged_RaisesEventsInOrderAndAppliesSuggestedRectangle()
    {
        // A top-level form receives a DPI change to a higher-DPI monitor. Children are notified
        // before the form's DpiChanged event and after it, with plain EventArgs. The form reports
        // the old/new DPI, moves to the suggested rectangle, and the child tree is rescaled.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            using DpiTestPanel panel = new() { Bounds = new Rectangle(10, 10, 200, 150) };
            using DpiTestButton button = new() { Bounds = new Rectangle(20, 30, 80, 40) };
            panel.Controls.Add(button);
            form.Controls.Add(panel);
            _ = form.Handle;
            _ = panel.Handle;
            _ = button.Handle;

            form.PerformAutoScale();
            SizeF dimensions = form.CurrentAutoScaleDimensions;
            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Rectangle oldBounds = form.Bounds;
            Rectangle panelBounds = panel.Bounds;
            Rectangle buttonBounds = button.Bounds;
            Rectangle suggested = new(oldBounds.X + 30, oldBounds.Y + 40, 600, 500);

            List<string> log = [];
            DpiChangedEventArgs? formArgs = null;
            form.DpiChanged += (sender, e) =>
            {
                sender.Should().BeSameAs(form);
                formArgs = e;
                log.Add("form-changed");
            };

            panel.DpiChangedBeforeParent += (sender, e) =>
            {
                sender.Should().BeSameAs(panel);
                e.Should().BeSameAs(EventArgs.Empty);
                panel.DeviceDpi.Should().Be(newDpi);
                log.Add("panel-before");
            };
            button.DpiChangedBeforeParent += (sender, e) =>
            {
                sender.Should().BeSameAs(button);
                e.Should().BeSameAs(EventArgs.Empty);
                button.DeviceDpi.Should().Be(newDpi);
                log.Add("button-before");
            };
            panel.DpiChangedAfterParent += (sender, e) =>
            {
                sender.Should().BeSameAs(panel);
                e.Should().BeSameAs(EventArgs.Empty);
                log.Add("panel-after");
            };
            button.DpiChangedAfterParent += (sender, e) =>
            {
                sender.Should().BeSameAs(button);
                e.Should().BeSameAs(EventArgs.Empty);
                log.Add("button-after");
            };

            SendDpiChange(form, panel, button, newDpi, suggested);

            // Each message raises exactly one event when it is handled, and children already
            // report the new DPI when their "before parent" event fires (asserted in the handlers).
            log.Should().Equal("button-before", "panel-before", "form-changed", "panel-after", "button-after");

            formArgs.Should().NotBeNull();
            formArgs!.DeviceDpiOld.Should().Be(oldDpi);
            formArgs.DeviceDpiNew.Should().Be(newDpi);
            formArgs.SuggestedRectangle.Should().Be(suggested);
            formArgs.Cancel.Should().BeFalse();
            formArgs.ToString().Should().Be($"was: {oldDpi}, now: {newDpi}");

            form.DeviceDpi.Should().Be(newDpi);
            panel.DeviceDpi.Should().Be(newDpi);
            button.DeviceDpi.Should().Be(newDpi);
            form.Bounds.Should().Be(suggested);
            // Children are scaled exactly once by the font autoscale factor, not twice.
            SizeF factor = ContainerControl.GetCurrentAutoScaleFactor(form.CurrentAutoScaleDimensions, dimensions);
            factor.Width.Should().BeGreaterThan(1);
            factor.Height.Should().BeGreaterThan(1);
            panel.Bounds.Should().Be(Scale(panelBounds, factor));
            button.Bounds.Should().Be(Scale(buttonBounds, factor));
            form.IsHandleCreated.Should().BeTrue();
            panel.IsHandleCreated.Should().BeTrue();
            button.IsHandleCreated.Should().BeTrue();
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_AutoScaleModeDpi_ScalesClientArea()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                ClientSize = new Size(384, 261)
            };
            using DpiTestPanel panel = new()
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Bounds = new Rectangle(184, 161, 200, 100)
            };
            form.Controls.Add(panel);
            _ = form.Handle;
            _ = panel.Handle;

            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size nativeFrameSize = form.Size - form.ClientSize;
            Size scaledWindowSize = GetDpiScaledSize(form, newDpi);
            Size pendingWindowSize = new(500, 400);
            Size scaledPendingWindowSize = GetDpiScaledSize(form, newDpi, pendingWindowSize);
            Rectangle suggestedBounds = new(
                form.Left,
                form.Top,
                scaledWindowSize.Width,
                scaledWindowSize.Height);
            Size expectedClientSize = new(
                (int)Math.Round(form.ClientSize.Width * (double)newDpi / oldDpi),
                (int)Math.Round(form.ClientSize.Height * (double)newDpi / oldDpi));

            CreateParams createParams = form.GetCreateParams();
            RECT adornments = default;
            PInvoke.AdjustWindowRectExForDpi(
                ref adornments,
                (WINDOW_STYLE)createParams.Style,
                bMenu: false,
                (WINDOW_EX_STYLE)createParams.ExStyle,
                (uint)newDpi);

            Size expectedWindowSize = expectedClientSize + adornments.Size;

            scaledWindowSize.Should().Be(expectedWindowSize);
            Size expectedPendingClientSize = new(
                (int)Math.Round((pendingWindowSize.Width - (form.Size.Width - form.ClientSize.Width)) * (double)newDpi / oldDpi),
                (int)Math.Round((pendingWindowSize.Height - (form.Size.Height - form.ClientSize.Height)) * (double)newDpi / oldDpi));
            Size expectedPendingWindowSize = expectedPendingClientSize + adornments.Size;
            scaledPendingWindowSize.Should().Be(expectedPendingWindowSize);
            scaledPendingWindowSize.Should().NotBe(scaledWindowSize);

            GetDpiScaledSize(form, newDpi).Should().Be(scaledWindowSize);
            SendDpiChange(form, panel, button: null, newDpi, suggestedBounds);

            form.Size.Should().Be(suggestedBounds.Size);
            panel.Bounds.Should().Be(new Rectangle(368, 322, 400, 200));
            Size expectedNativeClientSize = expectedWindowSize - nativeFrameSize;
            form.ClientSize.Should().Be(expectedNativeClientSize);
            (form.ClientSize.Width - panel.Right).Should().Be(expectedNativeClientSize.Width - expectedClientSize.Width);
            (form.ClientSize.Height - panel.Bottom).Should().Be(expectedNativeClientSize.Height - expectedClientSize.Height);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_WmDpiChanged_LayoutOrResizeHandler_PreservesRequestedSize(bool useLayout)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((useLayoutString) =>
        {
            bool resizeInLayout = bool.Parse(useLayoutString);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                ClientSize = new Size(384, 261)
            };
            using DpiTestPanel panel = new()
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Bounds = new Rectangle(184, 161, 200, 100)
            };
            form.Controls.Add(panel);
            form.Show();
            _ = panel.Handle;

            int newDpi = form.DeviceDpi * 2;
            Size suggestedSize = GetDpiScaledSize(form, newDpi);
            Size requestedSize = Size.Empty;
            bool resized = false;

            void ResizeForm()
            {
                if (resized || form.DeviceDpi != newDpi)
                {
                    return;
                }

                resized = true;
                requestedSize = form.Size + new Size(173, 109);
                form.Size = requestedSize;
                form.Size.Should().Be(requestedSize);
            }

            if (resizeInLayout)
            {
                form.Layout += (_, _) => ResizeForm();
            }
            else
            {
                form.Resize += (_, _) => ResizeForm();
            }

            SendDpiChange(form, panel, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            resized.Should().BeTrue();
            requestedSize.Should().NotBe(suggestedSize);
            form.Size.Should().Be(requestedSize);
        }, useLayout.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_LayoutHandlerNoOpResize_StillCorrectsScrollbarSpace()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                AutoScroll = true,
                AutoScrollMinSize = new Size(260, 160),
                ClientSize = new Size(202, 102)
            };
            _ = form.Handle;
            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 3 / 2;
            Size originalClientSize = form.ClientSize;
            Size suggestedSize = GetDpiScaledSize(form, newDpi);
            bool layoutCalled = false;
            form.Layout += (_, _) =>
            {
                if (form.DeviceDpi == newDpi)
                {
                    layoutCalled = true;
                    Size currentSize = form.Size;
                    form.Size = currentSize;
                }
            };

            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            Size expectedClientSize = new(
                (int)Math.Round(originalClientSize.Width * (double)newDpi / oldDpi),
                (int)Math.Round(originalClientSize.Height * (double)newDpi / oldDpi));
            Size expectedSize = GetWindowSizeForClientSize(form, expectedClientSize, newDpi);
            layoutCalled.Should().BeTrue();
            form.HasHScroll.Should().BeFalse();
            form.HasVScroll.Should().BeFalse();
            expectedSize.Should().NotBe(suggestedSize);
            form.Size.Should().Be(expectedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_OnGetOverrideReceivesLegacyInitialSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestFormWithDpiScaledSizeOverride form = new() { AutoScaleMode = AutoScaleMode.Dpi };
            _ = form.Handle;

            Size pendingSize = new(500, 400);
            int newDpi = form.DeviceDpi * 2;
            GetDpiScaledSize(form, newDpi, pendingSize);

            form.DpiScaledSizeInput.Should().Be(Size.Empty);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_OnGetOverloadDoesNotCauseAmbiguousMatch()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm baseForm = new() { AutoScaleMode = AutoScaleMode.Dpi, Size = new Size(400, 300) };
            using DpiTestFormWithOnGetDpiScaledSizeOverload overloadedForm = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300)
            };
            _ = baseForm.Handle;
            _ = overloadedForm.Handle;

            int newDpi = baseForm.DeviceDpi * 2;
            Size pendingSize = new(500, 400);
            Size expectedSize = GetDpiScaledSize(baseForm, newDpi, pendingSize);
            Size actualSize = GetDpiScaledSize(overloadedForm, newDpi, pendingSize);

            actualSize.Should().Be(expectedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_AutoScaleModeDpi_CacheMissPreservesPendingSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            _ = form.Handle;

            int originalDpi = form.DeviceDpi;
            int intermediateDpi = originalDpi * 2;
            Size intermediateSize = GetDpiScaledSize(form, intermediateDpi);
            SendDpiChange(form, panel: null, button: null, intermediateDpi, new Rectangle(0, 0, intermediateSize.Width, intermediateSize.Height));

            form.AutoScaleMode = AutoScaleMode.Dpi;
            Size pendingSize = new(500, 400);
            int targetDpi = originalDpi + 24;
            Size scaledSize = GetDpiScaledSize(form, targetDpi, pendingSize);
            CreateParams createParams = form.GetCreateParams();
            RECT oldAdornment = default;
            RECT newAdornment = default;
            PInvoke.AdjustWindowRectExForDpi(
                ref oldAdornment,
                (WINDOW_STYLE)createParams.Style,
                bMenu: false,
                (WINDOW_EX_STYLE)createParams.ExStyle,
                (uint)form.DeviceDpi);
            PInvoke.AdjustWindowRectExForDpi(
                ref newAdornment,
                (WINDOW_STYLE)createParams.Style,
                bMenu: false,
                (WINDOW_EX_STYLE)createParams.ExStyle,
                (uint)targetDpi);
            Size expectedSize = new(
                (int)Math.Round((pendingSize.Width - oldAdornment.Width) * (double)targetDpi / form.DeviceDpi)
                    + newAdornment.Width,
                (int)Math.Round((pendingSize.Height - oldAdornment.Height) * (double)targetDpi / form.DeviceDpi)
                    + newAdornment.Height);

            scaledSize.Should().Be(expectedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_AutoScaleModeDpi_CacheHitPreservesPendingSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            _ = form.Handle;

            int originalDpi = form.DeviceDpi;
            int intermediateDpi = originalDpi * 2;
            Size intermediateSize = GetDpiScaledSize(form, intermediateDpi);
            SendDpiChange(
                form,
                panel: null,
                button: null,
                intermediateDpi,
                new Rectangle(0, 0, intermediateSize.Width, intermediateSize.Height));

            form.AutoScaleMode = AutoScaleMode.Dpi;
            Size pendingSize = new(500, 400);
            Size scaledSize = GetDpiScaledSize(form, originalDpi, pendingSize);
            CreateParams createParams = form.GetCreateParams();
            RECT oldAdornment = default;
            RECT newAdornment = default;
            PInvoke.AdjustWindowRectExForDpi(
                ref oldAdornment,
                (WINDOW_STYLE)createParams.Style,
                bMenu: false,
                (WINDOW_EX_STYLE)createParams.ExStyle,
                (uint)form.DeviceDpi);
            PInvoke.AdjustWindowRectExForDpi(
                ref newAdornment,
                (WINDOW_STYLE)createParams.Style,
                bMenu: false,
                (WINDOW_EX_STYLE)createParams.ExStyle,
                (uint)originalDpi);
            Size expectedSize = new(
                (int)Math.Round((pendingSize.Width - oldAdornment.Width) * (double)originalDpi / form.DeviceDpi)
                    + newAdornment.Width,
                (int)Math.Round((pendingSize.Height - oldAdornment.Height) * (double)originalDpi / form.DeviceDpi)
                    + newAdornment.Height);

            scaledSize.Should().Be(expectedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_AutoScroll_PreservesScrollbarSpace()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            foreach ((int minWidth, int minHeight, bool hasVScroll, bool hasHScroll) in new[]
            {
                (0, 500, true, false),
                (500, 0, false, true),
                (500, 500, true, true)
            })
            {
                using DpiTestForm form = new()
                {
                    AutoScaleMode = AutoScaleMode.Dpi,
                    AutoScroll = true,
                    AutoScrollMinSize = new Size(minWidth, minHeight),
                    ClientSize = new Size(201, 101)
                };
                _ = form.Handle;
                form.HasVScroll.Should().Be(hasVScroll);
                form.HasHScroll.Should().Be(hasHScroll);

                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 3 / 2;
                Size originalSize = form.Size;
                Size scaledSize = GetDpiScaledSize(form, newDpi);
                CreateParams createParams = form.GetCreateParams();
                RECT oldAdornments = default;
                RECT adornments = default;
                PInvoke.AdjustWindowRectExForDpi(
                    ref oldAdornments,
                    (WINDOW_STYLE)createParams.Style,
                    bMenu: false,
                    (WINDOW_EX_STYLE)createParams.ExStyle,
                    (uint)oldDpi);
                PInvoke.AdjustWindowRectExForDpi(
                    ref adornments,
                    (WINDOW_STYLE)createParams.Style,
                    bMenu: false,
                    (WINDOW_EX_STYLE)createParams.ExStyle,
                    (uint)newDpi);

                int newScrollWidth = hasVScroll
                    ? SystemInformation.GetVerticalScrollBarWidthForDpi(newDpi)
                    : 0;
                int newScrollHeight = hasHScroll
                    ? SystemInformation.GetHorizontalScrollBarHeightForDpi(newDpi)
                    : 0;
                int oldScrollWidth = hasVScroll
                    ? SystemInformation.GetVerticalScrollBarWidthForDpi(oldDpi)
                    : 0;
                int oldScrollHeight = hasHScroll
                    ? SystemInformation.GetHorizontalScrollBarHeightForDpi(oldDpi)
                    : 0;
                int expectedClientWidth = (int)Math.Round(
                    (form.Size.Width - oldAdornments.Width - oldScrollWidth) * (double)newDpi / oldDpi);
                int expectedClientHeight = (int)Math.Round(
                    (form.Size.Height - oldAdornments.Height - oldScrollHeight) * (double)newDpi / oldDpi);
                scaledSize.Should().Be(new Size(
                    expectedClientWidth + adornments.Width + newScrollWidth,
                    expectedClientHeight + adornments.Height + newScrollHeight));

                SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Left, form.Top, scaledSize.Width, scaledSize.Height));
                AssertClientSizeMatchesNativeWindow(form);
                form.Size.Should().Be(GetWindowSizeForClientSize(
                    form,
                    new Size(expectedClientWidth, expectedClientHeight),
                    newDpi));
                form.HasVScroll.Should().Be(hasVScroll);
                form.HasHScroll.Should().Be(hasHScroll);
                Size reverseSize = GetDpiScaledSize(form, oldDpi);
                reverseSize.Should().Be(originalSize);
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_AutoScroll_UpdatesScrollbarVisibilityAfterDpiChange()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            foreach ((Size minSize, bool hasHScroll, bool hasVScroll) in new[]
            {
                (new Size(260, 0), true, false),
                (new Size(0, 160), false, true),
                (new Size(260, 160), true, true)
            })
            {
                using DpiTestForm form = new()
                {
                    AutoScaleMode = AutoScaleMode.Dpi,
                    AutoScroll = true,
                    AutoScrollMinSize = minSize,
                    ClientSize = new Size(202, 102)
                };
                _ = form.Handle;
                form.HasHScroll.Should().Be(hasHScroll);
                form.HasVScroll.Should().Be(hasVScroll);

                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 3 / 2;
                Size scaledWindowSize = GetDpiScaledSize(form, newDpi);
                Size originalClientSize = form.ClientSize;
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    newDpi,
                    new Rectangle(form.Location, scaledWindowSize));

                form.HasHScroll.Should().BeFalse();
                form.HasVScroll.Should().BeFalse();
                form.DisplayRectangle.Size.Should().Be(form.ClientSize);
                AssertClientSizeMatchesNativeWindow(form);
                Size expectedScaledClientSize = new(
                    (int)Math.Round(originalClientSize.Width * (double)newDpi / oldDpi),
                    (int)Math.Round(originalClientSize.Height * (double)newDpi / oldDpi));
                form.Size.Should().Be(GetWindowSizeForClientSize(form, expectedScaledClientSize, newDpi));

                Size reverseWindowSize = GetDpiScaledSize(form, oldDpi);
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    oldDpi,
                    new Rectangle(form.Location, reverseWindowSize));

                form.ClientSize.Should().Be(originalClientSize);
                form.HasHScroll.Should().Be(hasHScroll);
                form.HasVScroll.Should().Be(hasVScroll);
                if (hasHScroll)
                {
                    form.DisplayRectangle.Width.Should().Be(minSize.Width);
                }
                else
                {
                    form.DisplayRectangle.Width.Should().Be(form.ClientSize.Width);
                }

                if (hasVScroll)
                {
                    form.DisplayRectangle.Height.Should().Be(minSize.Height);
                }
                else
                {
                    form.DisplayRectangle.Height.Should().Be(form.ClientSize.Height);
                }
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_ManualScrollBars_PreservesScrollbarSpace()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            foreach ((bool vertical, bool horizontal) in new[]
            {
                (true, false),
                (false, true),
                (true, true)
            })
            {
                using DpiTestForm form = new()
                {
                    AutoScaleMode = AutoScaleMode.Dpi,
                    ClientSize = new Size(202, 102)
                };
                form.VerticalScroll.Visible = vertical;
                form.HorizontalScroll.Visible = horizontal;
                _ = form.Handle;

                form.HasVScroll.Should().BeFalse();
                form.HasHScroll.Should().BeFalse();
                CreateParams createParams = form.GetCreateParams();
                if (vertical)
                {
                    (createParams.Style & (int)WINDOW_STYLE.WS_VSCROLL).Should().NotBe(0);
                }

                if (horizontal)
                {
                    (createParams.Style & (int)WINDOW_STYLE.WS_HSCROLL).Should().NotBe(0);
                }

                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 3 / 2;
                Size originalSize = form.Size;
                Size originalClientSize = form.ClientSize;
                Size scaledSize = GetDpiScaledSize(form, newDpi);
                RECT oldAdornments = default;
                RECT newAdornments = default;
                PInvoke.AdjustWindowRectExForDpi(
                    ref oldAdornments,
                    (WINDOW_STYLE)createParams.Style,
                    bMenu: false,
                    (WINDOW_EX_STYLE)createParams.ExStyle,
                    (uint)oldDpi);
                PInvoke.AdjustWindowRectExForDpi(
                    ref newAdornments,
                    (WINDOW_STYLE)createParams.Style,
                    bMenu: false,
                    (WINDOW_EX_STYLE)createParams.ExStyle,
                    (uint)newDpi);

                int oldScrollWidth = vertical
                    ? SystemInformation.GetVerticalScrollBarWidthForDpi(oldDpi)
                    : 0;
                int newScrollWidth = vertical
                    ? SystemInformation.GetVerticalScrollBarWidthForDpi(newDpi)
                    : 0;
                int oldScrollHeight = horizontal
                    ? SystemInformation.GetHorizontalScrollBarHeightForDpi(oldDpi)
                    : 0;
                int newScrollHeight = horizontal
                    ? SystemInformation.GetHorizontalScrollBarHeightForDpi(newDpi)
                    : 0;
                double scaleFactor = (double)newDpi / oldDpi;
                Size expectedScaledClientSize = new(
                    (int)Math.Round((originalSize.Width - oldAdornments.Width - oldScrollWidth) * scaleFactor),
                    (int)Math.Round((originalSize.Height - oldAdornments.Height - oldScrollHeight) * scaleFactor));
                Size expectedSize = new(
                    expectedScaledClientSize.Width + newAdornments.Width + newScrollWidth,
                    expectedScaledClientSize.Height + newAdornments.Height + newScrollHeight);

                scaledSize.Should().Be(expectedSize);
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    newDpi,
                    new Rectangle(form.Location, scaledSize));
                AssertClientSizeMatchesNativeWindow(form);
                form.Size.Should().Be(GetWindowSizeForClientSize(form, expectedScaledClientSize, newDpi));
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_PreservesZeroComponents()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            foreach ((bool minimum, Size constraint) in new[]
            {
                (true, new Size(200, 0)),
                (true, new Size(0, 200)),
                (false, new Size(700, 0)),
                (false, new Size(0, 700))
            })
            {
                using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Dpi, Size = new Size(400, 300) };
                if (minimum)
                {
                    form.MinimumSize = constraint;
                    form.MinimumSize.Should().Be(constraint);
                }
                else
                {
                    form.MaximumSize = constraint;
                    form.MaximumSize.Should().Be(constraint);
                }

                _ = form.Handle;
                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 2;
                Size expected = ScaleWindowSizeForDpi(form, constraint, oldDpi, newDpi);
                expected.Width = constraint.Width == 0 ? 0 : expected.Width;
                expected.Height = constraint.Height == 0 ? 0 : expected.Height;
                Size suggestedSize = GetDpiScaledSize(form, newDpi);
                SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

                if (minimum)
                {
                    form.MinimumSize.Should().Be(expected);
                    Size constrained = form.ApplyBoundsConstraints(0, 0, 1, 1).Size;
                    constrained.Width.Should().BeGreaterThanOrEqualTo(expected.Width);
                    constrained.Height.Should().BeGreaterThanOrEqualTo(expected.Height);
                }
                else
                {
                    form.MaximumSize.Should().Be(expected);
                    Size constrained = form.ApplyBoundsConstraints(0, 0, 5000, 5000).Size;
                    constrained.Width.Should().Be(expected.Width == 0 ? 5000 : expected.Width);
                    constrained.Height.Should().Be(expected.Height == 0 ? 5000 : expected.Height);
                }
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_ConstraintsOverrideNegotiatedSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestForm minimumForm = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(400, 300)
            };
            _ = minimumForm.Handle;
            int originalDpi = minimumForm.DeviceDpi;
            int higherDpi = originalDpi * 2;
            Size originalMinimumSize = minimumForm.MinimumSize;
            Size minimumSuggestedSize = GetDpiScaledSize(minimumForm, higherDpi);
            Size expectedMinimumSize = ScaleWindowSizeForDpi(
                minimumForm,
                originalMinimumSize,
                originalDpi,
                higherDpi);
            SendDpiChange(
                minimumForm,
                panel: null,
                button: null,
                higherDpi,
                new Rectangle(minimumForm.Location, minimumSuggestedSize));

            minimumForm.MinimumSize.Should().Be(expectedMinimumSize);
            minimumForm.Size.Should().Be(expectedMinimumSize);

            using DpiTestForm maximumForm = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300)
            };
            _ = maximumForm.Handle;
            originalDpi = maximumForm.DeviceDpi;
            higherDpi = originalDpi * 2;
            Size higherSuggestedSize = GetDpiScaledSize(maximumForm, higherDpi);
            SendDpiChange(
                maximumForm,
                panel: null,
                button: null,
                higherDpi,
                new Rectangle(maximumForm.Location, higherSuggestedSize));
            Size maximumAtHigherDpi = maximumForm.Size;
            maximumForm.MaximumSize = maximumAtHigherDpi;

            Size expectedMaximumSize = ScaleWindowSizeForDpi(
                maximumForm,
                maximumForm.MaximumSize,
                higherDpi,
                originalDpi);
            Size lowerSuggestedSize = GetDpiScaledSize(maximumForm, originalDpi);
            SendDpiChange(
                maximumForm,
                panel: null,
                button: null,
                originalDpi,
                new Rectangle(maximumForm.Location, lowerSuggestedSize));

            maximumForm.MaximumSize.Should().Be(expectedMaximumSize);
            maximumForm.Size.Should().Be(expectedMaximumSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_PendingResizeScalesConstraintsByClientArea()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(350, 250),
                MaximumSize = new Size(700, 600)
            };
            _ = form.Handle;

            Size originalMinimumSize = form.MinimumSize;
            Size originalMaximumSize = form.MaximumSize;
            int originalDpi = form.DeviceDpi;
            int higherDpi = originalDpi * 2;
            Size pendingSize = new(500, 400);
            Size higherSuggestedSize = GetDpiScaledSize(form, higherDpi, pendingSize);
            Size expectedMinimumAtHigherDpi = ScaleWindowSizeForDpi(
                form,
                originalMinimumSize,
                originalDpi,
                higherDpi);
            Size expectedMaximumAtHigherDpi = ScaleWindowSizeForDpi(
                form,
                originalMaximumSize,
                originalDpi,
                higherDpi);
            SendDpiChange(
                form,
                panel: null,
                button: null,
                higherDpi,
                new Rectangle(form.Location, higherSuggestedSize));

            form.MinimumSize.Should().Be(expectedMinimumAtHigherDpi);
            form.MaximumSize.Should().Be(expectedMaximumAtHigherDpi);
            form.Size.Should().Be(higherSuggestedSize);

            Size pendingSizeAtHigherDpi = form.Size - new Size(280, 220);
            Size lowerSuggestedSize = GetDpiScaledSize(form, originalDpi, pendingSizeAtHigherDpi);
            Size expectedMinimumAtLowerDpi = ScaleWindowSizeForDpi(
                form,
                expectedMinimumAtHigherDpi,
                higherDpi,
                originalDpi);
            Size expectedMaximumAtLowerDpi = ScaleWindowSizeForDpi(
                form,
                expectedMaximumAtHigherDpi,
                higherDpi,
                originalDpi);
            SendDpiChange(
                form,
                panel: null,
                button: null,
                originalDpi,
                new Rectangle(form.Location, lowerSuggestedSize));

            form.MinimumSize.Should().Be(expectedMinimumAtLowerDpi);
            form.MaximumSize.Should().Be(expectedMaximumAtLowerDpi);
            form.Size.Should().Be(lowerSuggestedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_NestedSizeNegotiationPreservesOuterRequest()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestFormWithDpiScaledSizeOverride form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(350, 250),
                MaximumSize = new Size(700, 600)
            };
            _ = form.Handle;

            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size outerPendingSize = new(500, 400);
            Size nestedPendingSize = new(450, 350);
            Size expectedOuterSize = GetDpiScaledSize(form, newDpi, outerPendingSize);
            Size expectedNestedSize = GetDpiScaledSize(form, newDpi, nestedPendingSize);
            Size originalMinimumSize = form.MinimumSize;
            Size originalMaximumSize = form.MaximumSize;
            form.NegotiateDpiSize = () => GetDpiScaledSize(form, newDpi, nestedPendingSize).Should().Be(expectedNestedSize);

            Size outerSize = GetDpiScaledSize(form, newDpi, outerPendingSize);
            outerSize.Should().Be(expectedOuterSize);
            SendDpiChange(
                form,
                panel: null,
                button: null,
                newDpi,
                new Rectangle(form.Location, outerSize));

            float xScaleFactor = (float)outerSize.Width / 400;
            float yScaleFactor = (float)outerSize.Height / 300;
            Size expectedMinimumSize = new(
                (int)Math.Round(originalMinimumSize.Width * xScaleFactor),
                (int)Math.Round(originalMinimumSize.Height * yScaleFactor));
            Size expectedMaximumSize = new(
                (int)Math.Round(originalMaximumSize.Width * xScaleFactor),
                (int)Math.Round(originalMaximumSize.Height * yScaleFactor));
            form.MinimumSize.Should().Be(expectedMinimumSize);
            form.MaximumSize.Should().Be(expectedMaximumSize);
            form.Size.Should().Be(outerSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_WmDpiChanged_MinMaxSize_InvalidatedNegotiationUsesBoundsScale(bool recreateHandle)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((recreateHandleString) =>
        {
            bool shouldRecreateHandle = bool.Parse(recreateHandleString);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80),
                MaximumSize = new Size(900, 700)
            };
            _ = form.Handle;

            Size originalMinimumSize = form.MinimumSize;
            Size originalMaximumSize = form.MaximumSize;
            Size originalSize = form.Size;
            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size pendingSize = new(500, 400);
            Size suggestedSize = GetDpiScaledSize(form, newDpi, pendingSize);

            if (shouldRecreateHandle)
            {
                form.RecreateHandleForTest();
            }
            else
            {
                form.AutoScaleMode = AutoScaleMode.Font;
                form.AutoScaleMode = AutoScaleMode.Dpi;
            }

            SendDpiChange(
                form,
                panel: null,
                button: null,
                newDpi,
                new Rectangle(form.Location, suggestedSize));

            float xScaleFactor = (float)suggestedSize.Width / originalSize.Width;
            float yScaleFactor = (float)suggestedSize.Height / originalSize.Height;
            Size expectedMinimumSize = new(
                (int)Math.Round(originalMinimumSize.Width * xScaleFactor),
                (int)Math.Round(originalMinimumSize.Height * yScaleFactor));
            Size expectedMaximumSize = new(
                (int)Math.Round(originalMaximumSize.Width * xScaleFactor),
                (int)Math.Round(originalMaximumSize.Height * yScaleFactor));
            form.MinimumSize.Should().Be(expectedMinimumSize);
            form.MaximumSize.Should().Be(expectedMaximumSize);
        }, recreateHandle.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_WmDpiChanged_HandlerInvalidatesNegotiation(bool recreateHandle)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((recreateHandleString) =>
        {
            bool shouldRecreateHandle = bool.Parse(recreateHandleString);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);
            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80),
                MaximumSize = new Size(900, 700)
            };
            _ = form.Handle;
            int newDpi = form.DeviceDpi * 2;
            Size suggestedSize = GetDpiScaledSize(form, newDpi, new Size(500, 400));
            Size sizeAfterHandler = Size.Empty;
            Size minimumAfterHandler = Size.Empty;
            Size maximumAfterHandler = Size.Empty;
            form.DpiChanged += (_, _) =>
            {
                if (shouldRecreateHandle)
                {
                    form.RecreateHandleForTest();
                }
                else
                {
                    form.AutoScaleMode = AutoScaleMode.Font;
                }

                sizeAfterHandler = form.Size;
                minimumAfterHandler = form.MinimumSize;
                maximumAfterHandler = form.MaximumSize;
            };

            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            float xScaleFactor = (float)suggestedSize.Width / sizeAfterHandler.Width;
            float yScaleFactor = (float)suggestedSize.Height / sizeAfterHandler.Height;
            form.MinimumSize.Should().Be(new Size(
                (int)Math.Round(minimumAfterHandler.Width * xScaleFactor),
                (int)Math.Round(minimumAfterHandler.Height * yScaleFactor)));
            form.MaximumSize.Should().Be(new Size(
                (int)Math.Round(maximumAfterHandler.Width * xScaleFactor),
                (int)Math.Round(maximumAfterHandler.Height * yScaleFactor)));
            form.Size.Should().Be(suggestedSize);
        }, recreateHandle.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_HandlerSizeQueryPreservesOuterNegotiation()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);
            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80)
            };
            _ = form.Handle;
            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size originalMinimumSize = form.MinimumSize;
            Size expectedMinimumSize = ScaleWindowSizeForDpi(form, originalMinimumSize, oldDpi, newDpi);
            Size suggestedSize = GetDpiScaledSize(form, newDpi, new Size(500, 400));
            form.DpiChanged += (_, _) => GetDpiScaledSize(form, newDpi + oldDpi, new Size(450, 350));

            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            form.MinimumSize.Should().Be(expectedMinimumSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinimumSizeChangedInvalidatesNegotiation()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);
            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80),
                MaximumSize = new Size(900, 700)
            };
            _ = form.Handle;
            Size originalMaximumSize = form.MaximumSize;
            int newDpi = form.DeviceDpi * 2;
            Size suggestedSize = GetDpiScaledSize(form, newDpi, new Size(500, 400));
            form.MinimumSizeChanged += (_, _) => form.AutoScaleMode = AutoScaleMode.Font;

            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            form.MaximumSize.Should().Be(new Size(originalMaximumSize.Width * 2, originalMaximumSize.Height * 2));
            form.Size.Should().Be(suggestedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_CustomNegotiatedSizeUsesBoundsScale()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            foreach (bool callBaseBeforeCustomSize in new[] { false, true })
            {
                using DpiTestFormWithDpiScaledSizeOverride form = new()
                {
                    AutoScaleMode = AutoScaleMode.Dpi,
                    Size = new Size(400, 300),
                    MinimumSize = new Size(100, 80),
                    MaximumSize = new Size(700, 600),
                    CustomDpiSize = new Size(600, 500),
                    CallBaseBeforeCustomDpiSize = callBaseBeforeCustomSize
                };
                _ = form.Handle;

                Size originalMinimumSize = form.MinimumSize;
                Size originalMaximumSize = form.MaximumSize;
                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 2;
                Size customSize = GetDpiScaledSize(form, newDpi, new Size(500, 400));
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    newDpi,
                    new Rectangle(form.Location, customSize));

                float xScaleFactor = (float)customSize.Width / 400;
                float yScaleFactor = (float)customSize.Height / 300;
                Size expectedMinimumSize = new(
                    (int)Math.Round(originalMinimumSize.Width * xScaleFactor),
                    (int)Math.Round(originalMinimumSize.Height * yScaleFactor));
                Size expectedMaximumSize = new(
                    (int)Math.Round(originalMaximumSize.Width * xScaleFactor),
                    (int)Math.Round(originalMaximumSize.Height * yScaleFactor));
                form.MinimumSize.Should().Be(expectedMinimumSize);
                form.MaximumSize.Should().Be(expectedMaximumSize);
                form.Size.Should().Be(customSize);
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_CustomSizeMatchingBaseResultUsesBoundsScale()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestForm defaultForm = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300)
            };
            using DpiTestFormWithDpiScaledSizeOverride customForm = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(101, 83),
                MaximumSize = new Size(700, 600),
                CallBaseBeforeCustomDpiSize = true
            };
            _ = defaultForm.Handle;
            _ = customForm.Handle;

            int oldDpi = defaultForm.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size pendingSize = new(500, 400);
            Size baseCalculatedSize = GetDpiScaledSize(defaultForm, newDpi, pendingSize);
            customForm.CustomDpiSize = baseCalculatedSize;
            Size customSize = GetDpiScaledSize(customForm, newDpi, pendingSize);
            customSize.Should().Be(baseCalculatedSize);

            Size originalMinimumSize = customForm.MinimumSize;
            Size originalMaximumSize = customForm.MaximumSize;
            SendDpiChange(
                customForm,
                panel: null,
                button: null,
                newDpi,
                new Rectangle(customForm.Location, customSize));

            float xScaleFactor = (float)customSize.Width / 400;
            float yScaleFactor = (float)customSize.Height / 300;
            Size expectedMinimumSize = new(
                (int)Math.Round(originalMinimumSize.Width * xScaleFactor),
                (int)Math.Round(originalMinimumSize.Height * yScaleFactor));
            Size expectedMaximumSize = new(
                (int)Math.Round(originalMaximumSize.Width * xScaleFactor),
                (int)Math.Round(originalMaximumSize.Height * yScaleFactor));
            customForm.MinimumSize.Should().Be(expectedMinimumSize);
            customForm.MaximumSize.Should().Be(expectedMaximumSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_PassThroughOverridePreservesNegotiatedSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);
            using DpiTestFormWithDpiScaledSizeOverride form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(101, 83)
            };
            _ = form.Handle;
            Size originalSize = form.Size;
            Size originalMinimumSize = form.MinimumSize;
            int newDpi = form.DeviceDpi * 2;
            Size suggestedSize = GetDpiScaledSize(form, newDpi, new Size(500, 400));
            Size expectedMinimumSize = new(
                (int)Math.Round(originalMinimumSize.Width * ((float)suggestedSize.Width / originalSize.Width)),
                (int)Math.Round(originalMinimumSize.Height * ((float)suggestedSize.Height / originalSize.Height)));

            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            form.MinimumSize.Should().Be(expectedMinimumSize);
            form.Size.Should().Be(suggestedSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxSize_OverrideReturningFalseUsesBoundsScale()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestFormWithDpiScaledSizeOverride form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80),
                MaximumSize = new Size(700, 600),
                ReturnFalseFromDpiScaledSize = true
            };
            _ = form.Handle;

            Size originalMinimumSize = form.MinimumSize;
            Size originalMaximumSize = form.MaximumSize;
            Size originalSize = form.Size;
            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Size pendingSize = new(500, 400);
            GetDpiScaledSize(form, newDpi, pendingSize, expectedHandled: false).Should().Be(pendingSize);
            form.DpiScaledSizeInput.Should().Be(Size.Empty);
            Size linearSuggestedSize = new(
                (int)Math.Round(pendingSize.Width * (double)newDpi / oldDpi),
                (int)Math.Round(pendingSize.Height * (double)newDpi / oldDpi));
            SendDpiChange(
                form,
                panel: null,
                button: null,
                newDpi,
                new Rectangle(form.Location, linearSuggestedSize));

            float xScaleFactor = (float)linearSuggestedSize.Width / originalSize.Width;
            float yScaleFactor = (float)linearSuggestedSize.Height / originalSize.Height;
            Size expectedMinimumSize = new(
                (int)Math.Round(originalMinimumSize.Width * xScaleFactor),
                (int)Math.Round(originalMinimumSize.Height * yScaleFactor));
            Size expectedMaximumSize = new(
                (int)Math.Round(originalMaximumSize.Width * xScaleFactor),
                (int)Math.Round(originalMaximumSize.Height * yScaleFactor));
            form.MinimumSize.Should().Be(expectedMinimumSize);
            form.MaximumSize.Should().Be(expectedMaximumSize);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_CustomSize_PreservesNegotiatedSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestFormWithDpiScaledSizeOverride form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                MinimumSize = new Size(350, 250),
                CustomDpiSize = new Size(420, 320)
            };
            _ = form.Handle;
            int newDpi = form.DeviceDpi * 2;
            Size customSize = GetDpiScaledSize(form, newDpi);
            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Left, form.Top, customSize.Width, customSize.Height));

            form.Size.Should().Be(customSize);
            form.MinimumSize.Width.Should().BeLessThanOrEqualTo(customSize.Width);
            form.MinimumSize.Height.Should().BeLessThanOrEqualTo(customSize.Height);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_ReturnTripRestoresBoundsWithoutDrift()
    {
        // A form moves to a higher-DPI monitor and back, several times. Each return trip must
        // restore the original form size (served by the form's per-DPI size cache when the
        // OS asks for the scaled size) and child layout within one pixel, so repeated
        // monitor transitions do not accumulate scaling drift.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            using DpiTestPanel panel = new() { Bounds = new Rectangle(10, 10, 200, 150) };
            using DpiTestButton button = new() { Bounds = new Rectangle(20, 30, 80, 40) };
            panel.Controls.Add(button);
            form.Controls.Add(panel);
            _ = form.Handle;
            _ = panel.Handle;
            _ = button.Handle;

            int originalDpi = form.DeviceDpi;
            int higherDpi = originalDpi * 2;
            Rectangle originalBounds = form.Bounds;
            Rectangle originalPanel = panel.Bounds;
            Rectangle originalButton = button.Bounds;

            List<(int Old, int New)> transitions = [];
            form.DpiChanged += (_, e) => transitions.Add((e.DeviceDpiOld, e.DeviceDpiNew));

            for (int i = 0; i < 3; i++)
            {
                Size higherSize = GetDpiScaledSize(form, higherDpi);
                higherSize.Width.Should().BeGreaterThan(originalBounds.Width);
                higherSize.Height.Should().BeGreaterThan(originalBounds.Height);
                Rectangle higherBounds = new(originalBounds.Location, higherSize);
                SendDpiChange(form, panel, button, higherDpi, higherBounds);
                form.DeviceDpi.Should().Be(higherDpi);
                form.Bounds.Should().Be(higherBounds);

                // The size for the original DPI is remembered from before the first transition.
                Size returnSize = GetDpiScaledSize(form, originalDpi);
                returnSize.Should().Be(originalBounds.Size);
                SendDpiChange(form, panel, button, originalDpi, new Rectangle(originalBounds.Location, returnSize));
                form.DeviceDpi.Should().Be(originalDpi);
                panel.DeviceDpi.Should().Be(originalDpi);
                button.DeviceDpi.Should().Be(originalDpi);
                form.Bounds.Should().Be(originalBounds);
                AssertWithin(panel.Bounds, originalPanel, 1);
                AssertWithin(button.Bounds, originalButton, 1);
            }

            transitions.Should().Equal(
                (originalDpi, higherDpi),
                (higherDpi, originalDpi),
                (originalDpi, higherDpi),
                (higherDpi, originalDpi),
                (originalDpi, higherDpi),
                (higherDpi, originalDpi));
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_CancelledByHandler_DoesNotApplySuggestedRectangle()
    {
        // A DpiChanged handler cancels the change: the form is not moved or resized to the
        // suggested rectangle and its children are not rescaled, but the new DPI is still recorded.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            using DpiTestButton button = new() { Bounds = new Rectangle(20, 30, 80, 40) };
            form.Controls.Add(button);
            _ = form.Handle;
            _ = button.Handle;

            int oldDpi = form.DeviceDpi;
            int newDpi = oldDpi * 2;
            Rectangle oldBounds = form.Bounds;
            Rectangle buttonBounds = button.Bounds;
            int callCount = 0;
            form.DpiChanged += (_, e) =>
            {
                callCount++;
                e.Cancel = true;
            };

            SendDpiChange(form, panel: null, button, newDpi, new Rectangle(0, 0, 700, 600));

            callCount.Should().Be(1);
            form.Bounds.Should().Be(oldBounds);
            button.Bounds.Should().Be(buttonBounds);
            form.DeviceDpi.Should().Be(newDpi);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_SameDpi_DoesNotRaiseEventOrChangeBounds()
    {
        // A DPI notification that reports the current DPI is ignored: no DpiChanged event
        // is raised and the suggested rectangle is not applied.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();

            using DpiTestForm form = new() { AutoScaleMode = AutoScaleMode.Font };
            _ = form.Handle;

            int dpi = form.DeviceDpi;
            Rectangle oldBounds = form.Bounds;
            int callCount = 0;
            form.DpiChanged += (_, _) => callCount++;

            SendDpiChange(form, panel: null, button: null, dpi, new Rectangle(0, 0, 700, 600));

            callCount.Should().Be(0);
            form.Bounds.Should().Be(oldBounds);
            form.DeviceDpi.Should().Be(dpi);
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    private static Rectangle Scale(Rectangle bounds, SizeF factor) => new(
        (int)Math.Round(bounds.X * factor.Width),
        (int)Math.Round(bounds.Y * factor.Height),
        (int)Math.Round(bounds.Width * factor.Width),
        (int)Math.Round(bounds.Height * factor.Height));

    private static Size ScaleWindowSizeForDpi(DpiTestForm form, Size size, int oldDpi, int newDpi)
    {
        CreateParams createParams = form.GetCreateParams();
        RECT oldAdornment = default;
        RECT newAdornment = default;
        PInvoke.AdjustWindowRectExForDpi(
            ref oldAdornment,
            (WINDOW_STYLE)createParams.Style,
            bMenu: false,
            (WINDOW_EX_STYLE)createParams.ExStyle,
            (uint)oldDpi);
        PInvoke.AdjustWindowRectExForDpi(
            ref newAdornment,
            (WINDOW_STYLE)createParams.Style,
            bMenu: false,
            (WINDOW_EX_STYLE)createParams.ExStyle,
            (uint)newDpi);

        int oldVerticalScrollBarWidth = (createParams.Style & (int)WINDOW_STYLE.WS_VSCROLL) != 0
            ? SystemInformation.GetVerticalScrollBarWidthForDpi(oldDpi)
            : 0;
        int oldHorizontalScrollBarHeight = (createParams.Style & (int)WINDOW_STYLE.WS_HSCROLL) != 0
            ? SystemInformation.GetHorizontalScrollBarHeightForDpi(oldDpi)
            : 0;
        int newVerticalScrollBarWidth = (createParams.Style & (int)WINDOW_STYLE.WS_VSCROLL) != 0
            ? SystemInformation.GetVerticalScrollBarWidthForDpi(newDpi)
            : 0;
        int newHorizontalScrollBarHeight = (createParams.Style & (int)WINDOW_STYLE.WS_HSCROLL) != 0
            ? SystemInformation.GetHorizontalScrollBarHeightForDpi(newDpi)
            : 0;

        double scaleFactor = (double)newDpi / oldDpi;
        return new Size(
            (int)Math.Round((size.Width - oldAdornment.Width - oldVerticalScrollBarWidth) * scaleFactor)
                + newAdornment.Width + newVerticalScrollBarWidth,
            (int)Math.Round((size.Height - oldAdornment.Height - oldHorizontalScrollBarHeight) * scaleFactor)
                + newAdornment.Height + newHorizontalScrollBarHeight);
    }

    private static Size GetWindowSizeForClientSize(DpiTestForm form, Size clientSize, int dpi)
    {
        CreateParams createParams = form.GetCreateParams();
        RECT rectangle = new(clientSize);
        PInvoke.AdjustWindowRectExForDpi(
            ref rectangle,
            (WINDOW_STYLE)createParams.Style,
            bMenu: false,
            (WINDOW_EX_STYLE)createParams.ExStyle,
            (uint)dpi);

        Size size = rectangle.Size;
        if ((createParams.Style & (int)WINDOW_STYLE.WS_VSCROLL) != 0)
        {
            size.Width += SystemInformation.GetVerticalScrollBarWidthForDpi(dpi);
        }

        if ((createParams.Style & (int)WINDOW_STYLE.WS_HSCROLL) != 0)
        {
            size.Height += SystemInformation.GetHorizontalScrollBarHeightForDpi(dpi);
        }

        return size;
    }

    private static void AssertWithin(Rectangle actual, Rectangle expected, int tolerance)
    {
        Math.Abs(actual.X - expected.X).Should().BeLessThanOrEqualTo(tolerance);
        Math.Abs(actual.Y - expected.Y).Should().BeLessThanOrEqualTo(tolerance);
        Math.Abs(actual.Width - expected.Width).Should().BeLessThanOrEqualTo(tolerance);
        Math.Abs(actual.Height - expected.Height).Should().BeLessThanOrEqualTo(tolerance);
    }

    private static void AssertClientSizeMatchesNativeWindow(Control control)
    {
        // Synthetic DPI messages do not move the HWND to a monitor with the requested DPI.
        PInvokeCore.GetClientRect(control, out RECT clientRect);
        control.ClientSize.Should().Be(new Size(clientRect.Width, clientRect.Height));
    }

    // Asks the form for its size at another DPI, as the OS does before WM_DPICHANGED.
    private static unsafe Size GetDpiScaledSize(
        DpiTestForm form,
        int dpi,
        Size? pendingSize = null,
        bool expectedHandled = true)
    {
        Size requestedSize = pendingSize ?? form.Size;
        SIZE size = new() { cx = requestedSize.Width, cy = requestedSize.Height };
        Message m = Message.Create(form.Handle, (int)PInvokeCore.WM_GETDPISCALEDSIZE, dpi, (nint)(&size));
        form.WndProc(ref m);
        ((nint)m.Result).Should().Be(expectedHandled ? 1 : 0);
        return new Size(size.cx, size.cy);
    }

    // Mirrors the OS sequence for a monitor change: children get the "before parent" message
    // (deepest first), the top-level window gets WM_DPICHANGED, then children get "after parent".
    private static unsafe void SendDpiChange(DpiTestForm form, DpiTestPanel? panel, DpiTestButton? button, int newDpi, Rectangle suggested)
    {
        nint dpiParam = (nint)PARAM.FromLowHigh(newDpi, newDpi);

        if (button is not null)
        {
            Message beforeButton = Message.Create(button.Handle, (int)PInvokeCore.WM_DPICHANGED_BEFOREPARENT, dpiParam, 0);
            button.WndProc(ref beforeButton);
        }

        if (panel is not null)
        {
            Message beforePanel = Message.Create(panel.Handle, (int)PInvokeCore.WM_DPICHANGED_BEFOREPARENT, dpiParam, 0);
            panel.WndProc(ref beforePanel);
        }

        RECT* rect = (RECT*)NativeMemory.Alloc((nuint)sizeof(RECT));
        try
        {
            *rect = suggested;
            Message dpiChanged = Message.Create(form.Handle, (int)PInvokeCore.WM_DPICHANGED, dpiParam, (nint)rect);
            form.WndProc(ref dpiChanged);
        }
        finally
        {
            NativeMemory.Free(rect);
        }

        if (panel is not null)
        {
            Message afterPanel = Message.Create(panel.Handle, (int)PInvokeCore.WM_DPICHANGED_AFTERPARENT, dpiParam, 0);
            panel.WndProc(ref afterPanel);
        }

        if (button is not null)
        {
            Message afterButton = Message.Create(button.Handle, (int)PInvokeCore.WM_DPICHANGED_AFTERPARENT, dpiParam, 0);
            button.WndProc(ref afterButton);
        }
    }

    private sealed class DpiTestPanel : Panel
    {
        public new void WndProc(ref Message m) => base.WndProc(ref m);
    }

    private sealed class DpiTestButton : Button
    {
        public new void WndProc(ref Message m) => base.WndProc(ref m);
    }

    private class DpiTestForm : Form
    {
        public new void WndProc(ref Message m) => base.WndProc(ref m);

        public void RecreateHandleForTest() => RecreateHandle();

        public CreateParams GetCreateParams() => CreateParams;

        public bool HasHScroll => HScroll;

        public bool HasVScroll => VScroll;
    }

    private sealed class DpiTestFormWithOnGetDpiScaledSizeOverload : DpiTestForm
    {
        protected new bool OnGetDpiScaledSize(int deviceDpiNew) => false;
    }

    private sealed class DpiTestFormWithDpiScaledSizeOverride : DpiTestForm
    {
        public Size CustomDpiSize { get; set; }

        public bool CallBaseBeforeCustomDpiSize { get; set; }

        public bool ReturnFalseFromDpiScaledSize { get; set; }

        public Action? NegotiateDpiSize { get; set; }

        public Size DpiScaledSizeInput { get; private set; }

        protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize)
        {
            DpiScaledSizeInput = desiredSize;
            Action? negotiateDpiSize = NegotiateDpiSize;
            NegotiateDpiSize = null;
            negotiateDpiSize?.Invoke();

            if (ReturnFalseFromDpiScaledSize)
            {
                return false;
            }

            if (!CustomDpiSize.IsEmpty)
            {
                if (CallBaseBeforeCustomDpiSize)
                {
                    base.OnGetDpiScaledSize(deviceDpiOld, deviceDpiNew, ref desiredSize);
                }

                desiredSize = CustomDpiSize;
                return true;
            }

            return base.OnGetDpiScaledSize(deviceDpiOld, deviceDpiNew, ref desiredSize);
        }
    }
}
