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
            AssertClientSizeMatchesNativeWindow(form);
            panel.Right.Should().Be(expectedClientSize.Width);
            panel.Bottom.Should().Be(expectedClientSize.Height);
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
    public void Form_WmGetDpiScaledSize_AutoScaleModeDpi_ClearsCachedFontSizeAndPreservesPendingSize()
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
                form.Size.Should().Be(scaledWindowSize);

                Size reverseWindowSize = GetDpiScaledSize(form, oldDpi);
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    oldDpi,
                    new Rectangle(form.Location, reverseWindowSize));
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

    [WinFormsTheory]
    [InlineData(125)]
    [InlineData(150)]
    public void Form_WmGetDpiScaledSize_ManualScrollBars_PreservesScrollbarSpace(int dpiScalePercent)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((scaleFactorString) =>
        {
            int scalePercent = int.Parse(scaleFactorString);
            double scaleFactor = scalePercent / 100d;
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
                int newDpi = (int)Math.Round(oldDpi * scaleFactor);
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
                double scaleFactorForDpi = (double)newDpi / oldDpi;
                Size expectedScaledClientSize = new(
                    (int)Math.Round((originalSize.Width - oldAdornments.Width - oldScrollWidth) * scaleFactorForDpi),
                    (int)Math.Round((originalSize.Height - oldAdornments.Height - oldScrollHeight) * scaleFactorForDpi));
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

                Size reverseSize = GetDpiScaledSize(form, oldDpi);
                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    oldDpi,
                    new Rectangle(form.Location, reverseSize));
                AssertClientSizeMatchesNativeWindow(form);
                Math.Abs(form.Size.Width - originalSize.Width).Should().BeLessThanOrEqualTo(1);
                Math.Abs(form.Size.Height - originalSize.Height).Should().BeLessThanOrEqualTo(1);
                Math.Abs(form.ClientSize.Width - originalClientSize.Width).Should().BeLessThanOrEqualTo(1);
                Math.Abs(form.ClientSize.Height - originalClientSize.Height).Should().BeLessThanOrEqualTo(1);
                form.HasVScroll.Should().BeFalse();
                form.HasHScroll.Should().BeFalse();
            }
        }, dpiScalePercent.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Form_WmDpiChanged_MinMaxSize_PreservesFixedAxis(bool fixedWidth)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((fixedWidthString) =>
        {
            bool useFixedWidth = bool.Parse(fixedWidthString);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            using DpiTestForm form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300),
                MinimumSize = new Size(100, 80),
                MaximumSize = new Size(700, 600)
            };
            form.SetStyleForTest(useFixedWidth ? ControlStyles.FixedWidth : ControlStyles.FixedHeight, true);
            _ = form.Handle;

            int newDpi = form.DeviceDpi * 2;
            Size suggestedSize = GetDpiScaledSize(form, newDpi);
            SendDpiChange(form, panel: null, button: null, newDpi, new Rectangle(form.Location, suggestedSize));

            if (useFixedWidth)
            {
                form.MinimumSize.Width.Should().Be(100);
                form.MaximumSize.Width.Should().Be(700);
            }
            else
            {
                form.MinimumSize.Height.Should().Be(80);
                form.MaximumSize.Height.Should().Be(600);
            }
        }, fixedWidth.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmDpiChanged_MinMaxBoundaries_UsePendingSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);

            foreach ((Size minimumSize, Size maximumSize) in new[]
            {
                (new Size(400, 300), new Size(800, 600)),
                (new Size(100, 80), new Size(400, 300)),
                (new Size(400, 300), new Size(400, 300)),
                (new Size(0, 100), Size.Empty),
                (new Size(100, 80), new Size(0, 600))
            })
            {
                using DpiTestForm form = new()
                {
                    AutoScaleMode = AutoScaleMode.Dpi,
                    Size = new Size(400, 300),
                    MinimumSize = minimumSize,
                    MaximumSize = maximumSize
                };
                _ = form.Handle;

                Size initialWindowSize = form.Size;
                Size initialMinimumSize = form.MinimumSize;
                Size initialMaximumSize = form.MaximumSize;
                int oldDpi = form.DeviceDpi;
                int newDpi = oldDpi * 2;
                Size pendingSize = new(500, 400);
                Size suggestedSize = GetDpiScaledSize(form, newDpi, pendingSize);
                float xScaleFactor = (float)suggestedSize.Width / initialWindowSize.Width;
                float yScaleFactor = (float)suggestedSize.Height / initialWindowSize.Height;
                Size expectedMinimumSize = new(
                    (int)Math.Round(initialMinimumSize.Width * xScaleFactor),
                    (int)Math.Round(initialMinimumSize.Height * yScaleFactor));
                Size expectedMaximumSize = new(
                    (int)Math.Round(initialMaximumSize.Width * xScaleFactor),
                    (int)Math.Round(initialMaximumSize.Height * yScaleFactor));

                SendDpiChange(
                    form,
                    panel: null,
                    button: null,
                    newDpi,
                    new Rectangle(form.Location, suggestedSize));

                form.MinimumSize.Should().Be(expectedMinimumSize);
                form.MaximumSize.Should().Be(expectedMaximumSize);
                if (expectedMinimumSize.Width > 0)
                {
                    form.Size.Width.Should().BeGreaterThanOrEqualTo(expectedMinimumSize.Width);
                }

                if (expectedMinimumSize.Height > 0)
                {
                    form.Size.Height.Should().BeGreaterThanOrEqualTo(expectedMinimumSize.Height);
                }

                if (expectedMaximumSize.Width > 0)
                {
                    form.Size.Width.Should().BeLessThanOrEqualTo(expectedMaximumSize.Width);
                }

                if (expectedMaximumSize.Height > 0)
                {
                    form.Size.Height.Should().BeLessThanOrEqualTo(expectedMaximumSize.Height);
                }

                if (expectedMinimumSize == expectedMaximumSize && !expectedMinimumSize.IsEmpty)
                {
                    form.Size.Should().Be(expectedMinimumSize);
                }
            }
        });

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsFact]
    public void Form_WmGetDpiScaledSize_NestedNegotiationPreservesOuterPendingSize()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            using DpiTestFormWithDpiScaledSizeOverride form = new()
            {
                AutoScaleMode = AutoScaleMode.Dpi,
                Size = new Size(400, 300)
            };
            _ = form.Handle;

            int newDpi = form.DeviceDpi * 2;
            Size outerPendingSize = new(500, 400);
            Size nestedPendingSize = new(450, 350);
            Size expectedOuterSize = GetDpiScaledSize(form, newDpi, outerPendingSize);
            Size expectedNestedSize = GetDpiScaledSize(form, newDpi, nestedPendingSize);
            form.NegotiateDpiSize = () =>
                GetDpiScaledSize(form, newDpi, nestedPendingSize).Should().Be(expectedNestedSize);

            GetDpiScaledSize(form, newDpi, outerPendingSize).Should().Be(expectedOuterSize);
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

        public CreateParams GetCreateParams() => CreateParams;

        public bool HasHScroll => HScroll;

        public bool HasVScroll => VScroll;

        public void SetStyleForTest(ControlStyles style, bool value) => SetStyle(style, value);
    }

    private sealed class DpiTestFormWithDpiScaledSizeOverride : DpiTestForm
    {
        public Size CustomDpiSize { get; set; }

        public Action? NegotiateDpiSize { get; set; }

        public Size DpiScaledSizeInput { get; private set; }

        protected override bool OnGetDpiScaledSize(int deviceDpiOld, int deviceDpiNew, ref Size desiredSize)
        {
            DpiScaledSizeInput = desiredSize;
            Action? negotiateDpiSize = NegotiateDpiSize;
            NegotiateDpiSize = null;
            negotiateDpiSize?.Invoke();

            if (!CustomDpiSize.IsEmpty)
            {
                desiredSize = CustomDpiSize;
                return true;
            }

            return base.OnGetDpiScaledSize(deviceDpiOld, deviceDpiNew, ref desiredSize);
        }
    }
}
