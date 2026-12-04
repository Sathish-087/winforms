// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Windows.Forms.Layout;
using System.Windows.Forms.UITests.Dpi;
using Windows.Win32.UI.HiDpi;

namespace System.Windows.Forms.UITests;

public class MDITests : ControlTestBase
{
    public MDITests(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [WinFormsFact]
    public async Task MDIForm_ResizeWhenMdiChildrenMinimizedAnchorBottom_DefaultAsync()
    {
        await RunTestAsync(form =>
        {
            using Form childForm = new()
            {
                MdiParent = form,
                WindowState = FormWindowState.Minimized
            };

            childForm.Show();

            int childFormMinimizedYPositionFromBottom = form.ClientSize.Height - childForm.Top;
            form.Height += 100;

            Assert.Equal(childFormMinimizedYPositionFromBottom, form.ClientSize.Height - childForm.Top);

            return Task.CompletedTask;
        });
    }

    [WinFormsFact]
    public async Task MDIForm_ResizeWhenMdiChildrenMinimizedAnchorBottom_FalseAsync()
    {
        await RunTestAsync(form =>
        {
            using Form childForm = new()
            {
                MdiParent = form,
                WindowState = FormWindowState.Minimized
            };
            form.MdiChildrenMinimizedAnchorBottom = false;

            childForm.Show();

            int childFormMinimizedTop = childForm.Top;
            form.Height += 100;

            Assert.Equal(childFormMinimizedTop, childForm.Top);

            return Task.CompletedTask;
        });
    }

    [WinFormsFact]
    public async Task MDIForm_ClosingChild_DoesNotSuppressScalingOfUnrelatedContainerAsync()
    {
        await RunTestAsync(form =>
        {
            using Form unrelatedForm = new()
            {
                AutoScaleDimensions = new SizeF(7F, 15F),
                AutoScaleMode = AutoScaleMode.Font,
                ClientSize = new Size(400, 300),
                StartPosition = FormStartPosition.Manual,
                Location = new Point(50, 50)
            };
            using UserControl container = new()
            {
                AutoScaleDimensions = new SizeF(7F, 15F),
                AutoScaleMode = AutoScaleMode.Font,
                Bounds = new Rectangle(40, 40, 200, 120)
            };
            using Button button = new()
            {
                Bounds = new Rectangle(10, 10, 80, 30)
            };
            container.Controls.Add(button);
            unrelatedForm.Controls.Add(container);
            unrelatedForm.Show();

            using Form childForm = new()
            {
                MdiParent = form
            };
            childForm.Show();
            childForm.Close();

            Rectangle containerBoundsBeforeFontChange = container.Bounds;
            using Font largerFont = new(unrelatedForm.Font.FontFamily, unrelatedForm.Font.Size * 1.5F);
            unrelatedForm.Font = largerFont;

            Assert.NotEqual(containerBoundsBeforeFontChange, container.Bounds);
            Assert.NotEqual(new Rectangle(10, 10, 80, 30), button.Bounds);

            return Task.CompletedTask;
        });
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MDIForm_HiddenContainer_FontChangedOnOrAfterHandleCreation_ScalesBoundsAsync(
        bool explicitFont,
        bool changeFontInHandleCreated)
    {
        await RunTestAsync(form =>
        {
            using Font initialFont = new(form.Font.FontFamily, 9F);
            using Font parentFont = new(initialFont.FontFamily, 12F);
            using Font laterFont = new(initialFont.FontFamily, 18F);
            using Form childForm = new()
            {
                MdiParent = form,
                AutoScaleMode = AutoScaleMode.Font,
                Font = initialFont
            };
            using UserControl container = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                Font = explicitFont ? initialFont : null,
                Bounds = new Rectangle(10, 10, 200, 120),
                Visible = false
            };
            using Button button = new()
            {
                Bounds = new Rectangle(10, 10, 80, 30)
            };
            container.Controls.Add(button);
            childForm.Controls.Add(container);
            container.AutoScaleDimensions = container.CurrentAutoScaleDimensions;
            childForm.AutoScaleDimensions = childForm.CurrentAutoScaleDimensions;
            childForm.Show();
            childForm.Font = parentFont;
            Assert.False(container.IsHandleCreated);

            Size initialContainerSize = container.Size;
            Size initialButtonSize = button.Size;
            SizeF initialDimensions = container.AutoScaleDimensions;
            if (changeFontInHandleCreated)
            {
                container.HandleCreated += (_, _) => ChangeFont();
            }

            container.Visible = true;
            Assert.True(container.IsHandleCreated);
            if (!changeFontInHandleCreated)
            {
                ChangeFont();
            }

            SizeF factor = new(
                container.CurrentAutoScaleDimensions.Width / initialDimensions.Width,
                container.CurrentAutoScaleDimensions.Height / initialDimensions.Height);
            Assert.Equal(
                Size.Round(new SizeF(
                    initialContainerSize.Width * factor.Width,
                    initialContainerSize.Height * factor.Height)),
                container.Size);
            Assert.Equal(
                Size.Round(new SizeF(
                    initialButtonSize.Width * factor.Width,
                    initialButtonSize.Height * factor.Height)),
                button.Size);

            return Task.CompletedTask;

            void ChangeFont()
            {
                container.Font = laterFont;
            }
        });
    }

    [WinFormsTheory]
    [InlineData(false, AutoScaleMode.None, false)]
    [InlineData(false, AutoScaleMode.None, true)]
    [InlineData(false, AutoScaleMode.Inherit, false)]
    [InlineData(false, AutoScaleMode.Inherit, true)]
    [InlineData(false, AutoScaleMode.Dpi, false)]
    [InlineData(false, AutoScaleMode.Dpi, true)]
    [InlineData(false, AutoScaleMode.Font, false)]
    [InlineData(false, AutoScaleMode.Font, true)]
    [InlineData(true, AutoScaleMode.None, false)]
    [InlineData(true, AutoScaleMode.None, true)]
    [InlineData(true, AutoScaleMode.Inherit, false)]
    [InlineData(true, AutoScaleMode.Inherit, true)]
    [InlineData(true, AutoScaleMode.Dpi, false)]
    [InlineData(true, AutoScaleMode.Dpi, true)]
    [InlineData(true, AutoScaleMode.Font, false)]
    [InlineData(true, AutoScaleMode.Font, true)]
    public async Task MDIForm_FontChanged_ScalesContainerModesCorrectlyAsync(
        bool anchorLayoutV2,
        AutoScaleMode autoScaleMode,
        bool createHandle)
    {
        await RunTestAsync(form =>
        {
            using Font initialFont = new(form.Font.FontFamily, 9F);
            using Font parentFont = new(initialFont.FontFamily, 13.5F);
            using Form parentForm = new()
            {
                AutoScaleDimensions = new SizeF(7F, 15F),
                AutoScaleMode = AutoScaleMode.Font,
                ClientSize = new Size(400, 300),
                Font = initialFont
            };
            using UserControl container = new()
            {
                AutoScaleMode = autoScaleMode,
                Bounds = new Rectangle(10, 10, 143, 100),
                Visible = false
            };
            using Button button = new()
            {
                Bounds = new Rectangle(10, 10, 40, 20)
            };
            using AnchorLayoutV2Scope scope = new(enable: anchorLayoutV2);

            container.Controls.Add(button);
            parentForm.Controls.Add(container);
            container.AutoScaleDimensions = container.CurrentAutoScaleDimensions;
            parentForm.Show();

            if (createHandle)
            {
                container.Visible = true;
            }

            Assert.Equal(createHandle, container.IsHandleCreated);
            Size containerSizeBeforeFontChange = container.Size;

            if (autoScaleMode == AutoScaleMode.Font && !createHandle)
            {
                // A stale child DPI must not make an ordinary parent-font change look like DPI scaling.
                container.DeviceDpiInternal = parentForm.DeviceDpi + 1;
            }

            parentForm.Font = parentFont;

            bool shouldScale = autoScaleMode == AutoScaleMode.Inherit
                || (autoScaleMode == AutoScaleMode.Font && createHandle);

            Assert.True(
                shouldScale == (container.Size != containerSizeBeforeFontChange),
                $"AutoScaleMode={autoScaleMode}, createHandle={createHandle}, before={containerSizeBeforeFontChange}, after={container.Size}");

            return Task.CompletedTask;
        });
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MDIForm_DpiChange_ScalesHandlelessContainerNestedInPanel(bool anchorLayoutV2)
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using AnchorLayoutV2Scope scope = new(enable: anchorLayoutV2);
            using Form form = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                ClientSize = new Size(400, 300)
            };
            using Panel panel = new()
            {
                Bounds = new Rectangle(10, 10, 360, 260)
            };
            using Panel newPanel = new()
            {
                Bounds = new Rectangle(10, 10, 360, 260)
            };
            using UserControl container = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                Bounds = new Rectangle(20, 20, 200, 120),
                Visible = false
            };
            using Button button = new()
            {
                Bounds = new Rectangle(10, 10, 80, 30)
            };

            container.Controls.Add(button);
            panel.Controls.Add(container);
            form.Controls.Add(panel);
            form.Controls.Add(newPanel);
            form.AutoScaleDimensions = form.CurrentAutoScaleDimensions;
            container.AutoScaleDimensions = container.CurrentAutoScaleDimensions;
            form.Show();

            Assert.False(container.IsHandleCreated);
            int initialDpi = form.DeviceDpi;
            Rectangle initialContainerBounds = container.Bounds;
            Rectangle initialButtonBounds = button.Bounds;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, panel, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newPanel, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, panel, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, newPanel, targetDpi);

            Assert.Equal(targetDpi, form.DeviceDpi);
            Assert.NotEqual(initialContainerBounds, container.Bounds);
            Assert.True(
                initialButtonBounds != button.Bounds,
                $"Button={button.Bounds}, Container={container.Bounds}, FormDpi={form.DeviceDpi}, "
                    + $"PanelDpi={panel.DeviceDpiInternal}, ContainerDpi={container.DeviceDpiInternal}, "
                    + $"FormFont={form.Font.Size}, ContainerFont={container.Font.Size}, "
                    + $"AutoScaleDimensions={container.AutoScaleDimensions}, "
                    + $"CurrentAutoScaleDimensions={container.CurrentAutoScaleDimensions}, "
                    + $"ButtonRequiredScaling={button.RequiredScaling}, "
                    + $"ButtonRequiredScalingEnabled={button.RequiredScalingEnabled}.");
            Assert.False(container.IsHandleCreated);

            Assert.Equal((int?)initialDpi, container.PendingDpiRescaleOldDpi);
            panel.Controls.Remove(container);
            newPanel.Controls.Add(container);
            Assert.Equal((int?)initialDpi, container.PendingDpiRescaleOldDpi);

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, panel, initialDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newPanel, initialDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, initialDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, panel, initialDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, newPanel, initialDpi);
            Assert.Null(container.PendingDpiRescaleOldDpi);
            Assert.Equal(initialContainerBounds, container.Bounds);
            Assert.Equal(initialButtonBounds, button.Bounds);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
            typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        }
    }

    [WinFormsFact]
    public async Task MDIForm_HiddenInheritedContainer_DoesNotDoubleScaleOnHandleCreationAsync()
    {
        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        try
        {
            await RunTestAsync(form =>
            {
                using Font initialFont = new(form.Font.FontFamily, 9F);
                using Font parentFont = new(initialFont.FontFamily, 13.5F);
                using Form parentForm = new()
                {
                    AutoScaleMode = AutoScaleMode.Font,
                    AutoScaleDimensions = new SizeF(7F, 15F),
                    ClientSize = new Size(400, 300),
                    Font = initialFont
                };
                using UserControl container = new()
                {
                    AutoScaleMode = AutoScaleMode.Inherit,
                    Bounds = new Rectangle(10, 10, 143, 100),
                    Visible = false
                };
                using Button button = new()
                {
                    Bounds = new Rectangle(10, 10, 40, 20)
                };
                container.Controls.Add(button);
                parentForm.Controls.Add(container);
                parentForm.Show();
                parentForm.Font = parentFont;

                Assert.False(container.IsHandleCreated);
                Assert.True(container.BoundsScaledByParent);
                Size containerSizeBeforeHandleCreation = container.Size;
                Size buttonSizeBeforeHandleCreation = button.Size;

                // Simulate the scaling callback raised during handle creation.
                container.TestAccessor.Dynamic.SetState(0x00040000, true); // Control.States.CreatingHandle
                try
                {
                    container.Scale(SizeF.Empty, new SizeF(1.5F, 1.5F), container, causedByFontChanged: true);
                }
                finally
                {
                    container.TestAccessor.Dynamic.SetState(0x00040000, false); // Control.States.CreatingHandle
                }

                Assert.Equal(containerSizeBeforeHandleCreation, container.Size);
                Assert.Equal(buttonSizeBeforeHandleCreation, button.Size);

                return Task.CompletedTask;
            });
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsFact]
    public async Task MDIForm_ReparentingHandlelessContainer_ClearsParentScalingMarkerAsync()
    {
        await RunTestAsync(form =>
        {
            using Font initialFont = new(form.Font.FontFamily, 9F);
            using Font parentFont = new(initialFont.FontFamily, 13.5F);
            using Form parentForm = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                AutoScaleDimensions = new SizeF(7F, 15F),
                ClientSize = new Size(400, 300),
                Font = initialFont
            };
            using UserControl container = new()
            {
                AutoScaleMode = AutoScaleMode.Inherit,
                Bounds = new Rectangle(10, 10, 143, 100),
                Visible = false
            };

            parentForm.Controls.Add(container);
            parentForm.Show();
            parentForm.Font = parentFont;

            Assert.True(container.BoundsScaledByParent);

            parentForm.Controls.Remove(container);

            Assert.False(container.BoundsScaledByParent);

            return Task.CompletedTask;
        });
    }

    [WinFormsFact]
    public void MDIForm_ReparentedHandlelessContainer_RescalesAtCurrentDpi()
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form form = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                ClientSize = new Size(400, 300),
                Location = new Point(50, 50),
                StartPosition = FormStartPosition.Manual
            };
            using Panel originalParent = new()
            {
                Bounds = new Rectangle(10, 10, 180, 240)
            };
            using Panel newParent = new()
            {
                Bounds = new Rectangle(200, 10, 180, 240)
            };
            using DpiRescalingUserControl container = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                Bounds = new Rectangle(10, 10, 143, 100),
                Visible = false
            };

            form.Controls.Add(originalParent);
            form.Controls.Add(newParent);
            originalParent.Controls.Add(container);
            form.AutoScaleDimensions = form.CurrentAutoScaleDimensions;
            container.AutoScaleDimensions = container.CurrentAutoScaleDimensions;
            form.Show();

            int initialDpi = form.DeviceDpi;
            int nativeDpi = (int)PInvoke.GetDpiForWindow(form);
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, originalParent, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newParent, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, originalParent, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, newParent, targetDpi);

            originalParent.Controls.Remove(container);
            newParent.Controls.Add(container);
            Rectangle boundsBeforeHandleCreation = container.Bounds;
            Assert.Equal((int?)initialDpi, container.PendingDpiRescaleOldDpi);
            container.DpiRescaleCalls.Clear();
            container.Visible = true;

            Assert.Equal(targetDpi, form.DeviceDpi);
            Assert.Equal(nativeDpi, container.DeviceDpi);
            Assert.Null(container.PendingDpiRescaleOldDpi);
            Assert.Collection(
                container.DpiRescaleCalls,
                call => Assert.Equal((initialDpi, nativeDpi), call));
            Assert.Equal(boundsBeforeHandleCreation, container.Bounds);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
            typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MDIChild_ScaleAnchorInfo_UsesDpiFactorOnlyDuringDpiScaling(bool isDpiScalingInProgress)
    {
        return RunTestAsync(form =>
        {
            using AnchorLayoutV2Scope scope = new(enable: true);
            using Form childForm = new()
            {
                MdiParent = form
            };
            using Button button = new()
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            childForm.Controls.Add(button);
            childForm.Show();

            Rectangle displayRectangle = childForm.DisplayRectangle;
            DefaultLayout.AnchorInfo anchorInfo = new()
            {
                Left = 10,
                Top = 12,
                Right = 14,
                Bottom = 16,
                DisplayRectangle = new Rectangle(
                    0,
                    0,
                    displayRectangle.Width * 2,
                    displayRectangle.Height * 2)
            };
            DefaultLayout.SetAnchorInfo(button, anchorInfo);

            SizeF dpiFactor = new(1.5F, 1.25F);
            SizeF expectedFactor = isDpiScalingInProgress
                ? dpiFactor
                : new SizeF(
                    (float)displayRectangle.Width / anchorInfo.DisplayRectangle.Width,
                    (float)displayRectangle.Height / anchorInfo.DisplayRectangle.Height);
            childForm.IsDpiScalingInProgress = isDpiScalingInProgress;

            DefaultLayout.ScaleAnchorInfo(button, dpiFactor);

            Assert.Equal((int)Math.Round(10 * expectedFactor.Width), anchorInfo.Left);
            Assert.Equal((int)Math.Round(12 * expectedFactor.Height), anchorInfo.Top);
            Assert.Equal((int)Math.Round(14 * expectedFactor.Width), anchorInfo.Right);
            Assert.Equal((int)Math.Round(16 * expectedFactor.Height), anchorInfo.Bottom);
            Assert.Equal(displayRectangle, anchorInfo.DisplayRectangle);

            return Task.CompletedTask;
        });
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MDIForm_ReopenedChild_AfterDpiChange_DoesNotDoubleScaleHandlelessContainer(bool anchorLayoutV2)
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        try
        {
            typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
            using AnchorLayoutV2Scope scope = new(enable: anchorLayoutV2);
            using Form form = new()
            {
                IsMdiContainer = true,
                AutoScaleMode = AutoScaleMode.Font,
                ClientSize = new Size(915, 681)
            };
            form.Show();
            int initialDpi = form.DeviceDpi;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, targetDpi);
            using Form firstChild = CreateDpiChildForm();
            firstChild.MdiParent = form;
            firstChild.WindowState = FormWindowState.Maximized;
            firstChild.Show();

            form.Width += 100;

            firstChild.Close();

            using Form reopenedChild = CreateDpiChildForm();
            reopenedChild.MdiParent = form;
            reopenedChild.WindowState = FormWindowState.Maximized;
            DpiRescalingUserControl customControl =
                (DpiRescalingUserControl)reopenedChild.Controls["customControl"]!;
            Assert.False(customControl.IsHandleCreated);
            int initialCustomControlDpi = customControl.DeviceDpi;
            Assert.NotEqual(form.DeviceDpi, initialCustomControlDpi);
            reopenedChild.Show();
            Control pictureBox = reopenedChild.Controls["pictureBox"]!;
            Control listView = reopenedChild.Controls["listView"]!;
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, pictureBox, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, customControl, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, listView, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_BEFOREPARENT, reopenedChild, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, reopenedChild, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, customControl, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, pictureBox, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED_AFTERPARENT, listView, targetDpi);
            AssertChildScaled(reopenedChild);

            void AssertChildScaled(Form child)
            {
                Control customControl = child.Controls["customControl"]!;
                Control pictureBox = child.Controls["pictureBox"]!;
                Control listView = child.Controls["listView"]!;

                Assert.Equal(targetDpi, child.DeviceDpi);
                Assert.Equal(form.DeviceDpi, customControl.DeviceDpi);
                Assert.Equal(pictureBox.Size, customControl.Size);
                Assert.Equal(pictureBox.Left, customControl.Left);
                Assert.Equal(pictureBox.Right, customControl.Right);
                Assert.True(
                    listView.Right < customControl.Left,
                    $"ListView={listView.Bounds}, custom={customControl.Bounds}, picture={pictureBox.Bounds}, "
                        + $"client={child.ClientSize}, form DPI={child.DeviceDpi}, custom DPI={customControl.DeviceDpi}, "
                        + $"list anchor right={DefaultLayout.GetAnchorInfo(listView)?.Right}, "
                        + $"custom anchor right={DefaultLayout.GetAnchorInfo(customControl)?.Right}, "
                        + $"list required scaling={listView.RequiredScaling}, "
                        + $"custom required scaling={customControl.RequiredScaling}.");
                Assert.True(child.ClientRectangle.Contains(listView.Bounds));
            }
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
            typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        }
    }

    private async Task RunTestAsync(Func<Form, Task> runTest)
    {
        await RunFormWithoutControlAsync(
            testDriverAsync: runTest,
            createForm: () =>
            {
                return new()
                {
                    IsMdiContainer = true,
                    ClientSize = new Size(640, 480),
                };
            });
    }

    private static Form CreateDpiChildForm()
    {
        Form childForm = new();
        childForm.SuspendLayout();
        childForm.AutoScaleDimensions = new SizeF(7F, 15F);
        childForm.AutoScaleMode = AutoScaleMode.Font;
        childForm.ClientSize = new Size(902, 393);

        DpiRescalingUserControl customControl = new();
        customControl.SuspendLayout();
        customControl.AutoScaleDimensions = new SizeF(7F, 15F);
        customControl.AutoScaleMode = AutoScaleMode.Font;
        customControl.BorderStyle = BorderStyle.FixedSingle;
        customControl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        customControl.Bounds = new Rectangle(796, 217, 100, 59);
        customControl.Name = "customControl";
        customControl.Controls.Add(new PictureBox
        {
            Dock = DockStyle.Fill
        });
        customControl.ResumeLayout(performLayout: false);
        customControl.PerformLayout();

        PictureBox pictureBox = new()
        {
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Bounds = new Rectangle(796, 305, 100, 59),
            Name = "pictureBox"
        };
        childForm.Controls.Add(new ListView
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Bounds = new Rectangle(9, 98, 770, 265),
            Name = "listView"
        });
        childForm.Controls.Add(pictureBox);
        childForm.Controls.Add(customControl);
        childForm.ResumeLayout(performLayout: false);
        childForm.PerformLayout();
        return childForm;
    }

    private sealed class DpiRescalingUserControl : UserControl
    {
        public List<(int OldDpi, int NewDpi)> DpiRescaleCalls { get; } = [];

        protected override void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew)
        {
            DpiRescaleCalls.Add((deviceDpiOld, deviceDpiNew));
            base.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
        }
    }
}
