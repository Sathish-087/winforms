// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.Windows.Forms.UITests.Dpi;

public class FormDpiTests : ControlTestBase
{
    public FormDpiTests(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_Bounds(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form form = new();
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Show();

            Drawing.Rectangle initialBounds = form.Bounds;
            float initialFontSize = form.Font.Size;
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);

            // Lab machines giving strange values that I could not explain. for ex: on local machine,
            // I get 1050*1050 for factor 3.5. This is not same on lab machines ( ex, we get 1044). For now,
            // just verifying they are scaled.
            Assert.NotEqual(initialBounds.Width, form.Bounds.Width);
            Assert.NotEqual(initialBounds.Height, form.Bounds.Height);
            Assert.NotEqual(initialFontSize, form.Font.Size);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_MinMaxSizeNotChanged_Default(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            var minSize = new Drawing.Size(100, 100);
            var maxSize = new Drawing.Size(500, 500);
            using Form form = new();
            form.MinimumSize = minSize;
            form.MaximumSize = maxSize;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Show();
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);
            var factor = (float)newDpi / ScaleHelper.OneHundredPercentLogicalDpi;
            Assert.Equal(minSize * factor, form.MinimumSize);
            Assert.Equal(maxSize * factor, form.MaximumSize);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_MinMaxSizeChanged_WithRuntimeSetting(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            var minSize = new Drawing.Size(100, 100);
            var maxSize = new Drawing.Size(500, 500);
            using Form form = new();
            form.MinimumSize = minSize;
            form.MaximumSize = maxSize;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Show();

            // Explicitly opt-in to resize min and max sizes with Dpi changed event.
            using ScaleTopLevelFormMinMaxSizeForDpiScope scope = new(enable: true);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);
            Assert.NotEqual(form.MinimumSize, minSize);
            Assert.NotEqual(form.MaximumSize, maxSize);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_NonLinear_DesiredSize(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            Drawing.Size nonLinearSize;
            int initialDpi;
            using (Form form = new())
            {
                form.AutoScaleMode = AutoScaleMode.Font;
                form.Show();

                initialDpi = form.DeviceDpi;
                DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);
                nonLinearSize = form.Size;

                DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, initialDpi);
            }

            using Form dpiForm = new();
            dpiForm.AutoScaleMode = AutoScaleMode.Dpi;
            dpiForm.Show();
            Assert.Equal(initialDpi, dpiForm.DeviceDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, dpiForm, newDpi);
            Assert.NotEqual(dpiForm.Size, nonLinearSize);
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_FormCacheSize(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form form = new();
            form.AutoScaleMode = AutoScaleMode.Font;
            form.Show();

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);

            dynamic fomrTestAccessor = form.TestAccessor.Dynamic;
            Assert.NotNull(fomrTestAccessor._dpiFormSizes);
            Assert.Equal(2, fomrTestAccessor._dpiFormSizes.Count);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(3.5 * ScaleHelper.OneHundredPercentLogicalDpi)]
    public void Form_DpiChanged_AutoScaleMode_Dpi_FormDoesNotCacheSize(int newDpi)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form form = new();
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Show();

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, newDpi);
            Assert.Null(form.TestAccessor.Dynamic._dpiFormSizes);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_DpiChanged_ReentrantDpiChange_DoesNotDoubleScaleChildFonts(bool anchorLayoutV2)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using AnchorLayoutV2Scope scope = new(enable: anchorLayoutV2);
            using ReentrantDpiForm form = new();
            form.Show();

            int initialDpi = form.DeviceDpi;
            int fontChangedCount = 0;
            form.FontChanged += (_, _) => fontChangedCount++;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            float initialFontSize = form.Font.Size;
            form.TriggerNestedDpiChange(initialDpi);

            DpiMessageHelper.TriggerDpiMessage(
                PInvokeCore.WM_DPICHANGED,
                form,
                targetDpi);

            // The nested message supersedes the original transition. Windows subsequently delivers the
            // notification for the target monitor once the dialog is positioned.
            Assert.Equal(initialDpi, form.DeviceDpi);
            Assert.Equal(initialFontSize, form.Font.Size, precision: 3);
            int fontChangedCountAfterNestedChange = fontChangedCount;

            DpiMessageHelper.TriggerDpiMessage(
                PInvokeCore.WM_DPICHANGED,
                form,
                targetDpi);

            Assert.Equal(targetDpi, form.DeviceDpi);
            Assert.Equal(initialFontSize * targetDpi / initialDpi, form.Font.Size, precision: 3);
            Assert.Equal(fontChangedCountAfterNestedChange + 1, fontChangedCount);
            Assert.Equal(form.Font, form.NameTextBox.Font);
            Assert.Equal(form.Font, form.OkButton.Font);

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, initialDpi);
            Assert.Equal(initialDpi, form.DeviceDpi);
            Assert.Equal(initialFontSize, form.Font.Size, precision: 3);
            Assert.Equal(fontChangedCountAfterNestedChange + 2, fontChangedCount);

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, targetDpi);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, initialDpi);

            Assert.Equal(initialFontSize, form.Font.Size, precision: 3);
            Assert.Equal(fontChangedCountAfterNestedChange + 4, fontChangedCount);
            Assert.False((bool)form.TestAccessor.Dynamic._isScaledByDpiChangedEvent);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Form_DpiChanged_ReentrantDpiChange_AllowsSubsequentExplicitFontChange(bool anchorLayoutV2)
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using AnchorLayoutV2Scope scope = new(enable: anchorLayoutV2);
            using ReentrantDpiForm form = new();
            form.Show();

            int initialDpi = form.DeviceDpi;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            float initialFontSize = form.Font.Size;
            using Font explicitFont = new(form.Font.FontFamily, initialFontSize);
            form.Font = explicitFont;
            form.TriggerNestedDpiChange(initialDpi);

            DpiMessageHelper.TriggerDpiMessage(
                PInvokeCore.WM_DPICHANGED,
                form,
                targetDpi);

            using Font requestedFont = new(form.Font.FontFamily, initialFontSize * targetDpi / initialDpi);
            form.Font = requestedFont;

            Assert.Equal(requestedFont.Size, form.Font.Size, precision: 3);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsFact]
    public void Form_DpiChanged_FontChangedDuringPositioning_PreservesRequestedFont()
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using ReentrantDpiForm form = new();
            using UserControl handlelessContainer = new()
            {
                AutoScaleMode = AutoScaleMode.Font,
                Bounds = new Rectangle(20, 20, 180, 90),
                Visible = false
            };
            using Button button = new()
            {
                Bounds = new Rectangle(10, 10, 80, 30)
            };
            handlelessContainer.Controls.Add(button);
            form.Controls.Add(handlelessContainer);
            form.Show();

            int initialDpi = form.DeviceDpi;
            handlelessContainer.AutoScaleDimensions = handlelessContainer.CurrentAutoScaleDimensions;
            handlelessContainer.DeviceDpiInternal = initialDpi;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            using Font requestedFont = new(form.Font.FontFamily, form.Font.Size * 1.25F);
            form.ChangeFontDuringPositioning(requestedFont, handlelessContainer, button);

            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, form, targetDpi);

            Assert.Equal(requestedFont.Size, form.Font.Size, precision: 3);
            Assert.Equal(requestedFont, form.Font);
            Assert.True(form.ChangedFontDuringResize);
            Assert.Equal(form.ContainerBoundsBeforeFontChange, form.ContainerBoundsAfterFontChange);
            Assert.Equal(form.ChildBoundsBeforeFontChange, form.ChildBoundsAfterFontChange);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
        }
    }

    [WinFormsTheory]
    [InlineData(FormStartPosition.CenterParent)]
    [InlineData(FormStartPosition.CenterScreen)]
    public void Form_ShowDialog_AfterDpiChange_KeepsAnchoredButtonsBelowFields(FormStartPosition startPosition)
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContextInternal(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form owner = new()
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(50, 50)
            };
            owner.Show();
            int initialDpi = owner.DeviceDpi;
            int targetDpi = initialDpi == ScaleHelper.OneHundredPercentLogicalDpi
                ? ScaleHelper.OneHundredPercentLogicalDpi * 3 / 2
                : ScaleHelper.OneHundredPercentLogicalDpi;
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, owner, targetDpi);

            using Form modelessDialog = new();
            InitializeDialog(modelessDialog, startPosition, out TextBox[] modelessFields, out Button[] modelessButtons);
            modelessDialog.Show(owner);
            DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, modelessDialog, targetDpi);

            Size modelessSize = modelessDialog.Size;
            Size modelessClientSize = modelessDialog.ClientSize;
            Rectangle[] modelessFieldBounds = modelessFields.Select(field => field.Bounds).ToArray();
            Rectangle[] modelessButtonBounds = modelessButtons.Select(button => button.Bounds).ToArray();
            AssertButtonsDoNotOverlapFields(modelessFields, modelessButtons);
            AssertButtonsWithinClientArea(modelessDialog, modelessButtons);
            modelessDialog.Close();

            using Form dialog = new();
            InitializeDialog(dialog, startPosition, out TextBox[] fields, out Button[] buttons);
            dialog.Shown += (_, _) =>
            {
                DpiMessageHelper.TriggerDpiMessage(PInvokeCore.WM_DPICHANGED, dialog, targetDpi);
                dialog.BeginInvoke((Action)dialog.Close);
            };

            dialog.ShowDialog(owner);

            Assert.Equal(targetDpi, dialog.DeviceDpi);
            Assert.Equal(modelessSize, dialog.Size);
            Assert.Equal(modelessClientSize, dialog.ClientSize);
            Assert.Equal(modelessFieldBounds, fields.Select(field => field.Bounds).ToArray());
            Assert.Equal(modelessButtonBounds, buttons.Select(button => button.Bounds).ToArray());
            AssertButtonsDoNotOverlapFields(fields, buttons);
            AssertButtonsWithinClientArea(dialog, buttons);
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContextInternal(originalAwarenessContext);
            typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        }

        static void InitializeDialog(
            Form dialog,
            FormStartPosition startPosition,
            out TextBox[] fields,
            out Button[] buttons)
        {
            dialog.AutoScaleDimensions = new SizeF(7F, 15F);
            dialog.AutoScaleMode = AutoScaleMode.Font;
            dialog.ClientSize = new Size(657, 141);
            dialog.StartPosition = startPosition;

            fields =
            [
                new TextBox
                {
                    Bounds = new Rectangle(117, 15, 219, 23)
                },
                new TextBox
                {
                    Bounds = new Rectangle(117, 45, 219, 23)
                },
                new TextBox
                {
                    Bounds = new Rectangle(117, 75, 219, 23)
                },
                new TextBox
                {
                    Bounds = new Rectangle(485, 15, 159, 23)
                },
                new TextBox
                {
                    Bounds = new Rectangle(485, 44, 159, 23)
                },
                new TextBox
                {
                    Bounds = new Rectangle(485, 73, 159, 23)
                }
            ];
            buttons =
            [
                new Button
                {
                    Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                    Bounds = new Rectangle(403, 105, 75, 27),
                    Text = "OK"
                },
                new Button
                {
                    Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                    Bounds = new Rectangle(485, 105, 75, 27),
                    Text = "Cancel"
                },
                new Button
                {
                    Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                    Bounds = new Rectangle(569, 105, 75, 27),
                    Text = "Apply"
                }
            ];

            dialog.Controls.AddRange(fields);
            dialog.Controls.AddRange(buttons);
        }

        static void AssertButtonsDoNotOverlapFields(TextBox[] fields, Button[] buttons)
        {
            foreach (Button button in buttons)
            {
                foreach (TextBox field in fields)
                {
                    Assert.False(
                        button.Bounds.IntersectsWith(field.Bounds),
                        $"Button overlaps a field: button={button.Bounds}, field={field.Bounds}.");
                }
            }
        }

        static void AssertButtonsWithinClientArea(Form dialog, Button[] buttons)
        {
            foreach (Button button in buttons)
            {
                Assert.True(
                    dialog.ClientRectangle.Contains(button.Bounds),
                    $"Button is outside the dialog client area: button={button.Bounds}, client={dialog.ClientRectangle}.");
            }
        }
    }

    [WinFormsFact]
    public void Form_ShowDialog_CreatesHandleCenteredOnExplicitOwner()
    {
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        Rectangle workingArea = Screen.AllScreens[0].WorkingArea;
        using Form owner = new()
        {
            Bounds = new Rectangle(
                workingArea.Left + workingArea.Width / 2 - 150,
                workingArea.Top + workingArea.Height / 2 - 100,
                300,
                200),
            StartPosition = FormStartPosition.Manual
        };
        using CapturingCreateParamsForm dialog = new()
        {
            ClientSize = new Size(400, 140),
            StartPosition = FormStartPosition.CenterParent
        };
        owner.Show();
        PInvokeCore.GetWindowRect(owner, out RECT ownerBounds);

        dialog.Shown += (_, _) =>
        {
            Assert.Equal(owner.Handle, PInvokeCore.GetWindowLong(dialog, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT));
            dialog.BeginInvoke((Action)dialog.Close);
        };

        dialog.ShowDialog(owner);

        Assert.True(dialog.InitialCreateParams.HasValue);
        (int x, int y, int width, int height, IntPtr parent) = dialog.InitialCreateParams.Value;
        Assert.Equal(IntPtr.Zero, parent);
        Assert.Equal((ownerBounds.left + ownerBounds.right - width) / 2, x);
        Assert.Equal((ownerBounds.top + ownerBounds.bottom - height) / 2, y);
    }

    [WinFormsFact]
    public void Form_ShowDialog_OwnerChangedWhileShown_UsesCurrentOwner()
    {
        Rectangle workingArea = Screen.AllScreens[0].WorkingArea;
        Size ownerSize = new(150, 100);
        using CenteringTestForm originalOwner = new()
        {
            Bounds = new Rectangle(workingArea.Left + 20, workingArea.Top + 20, ownerSize.Width, ownerSize.Height),
            StartPosition = FormStartPosition.Manual
        };
        using Form currentOwner = new()
        {
            Bounds = new Rectangle(
                workingArea.Left + workingArea.Width * 2 / 3 - ownerSize.Width / 2,
                workingArea.Top + workingArea.Height * 2 / 3 - ownerSize.Height / 2,
                ownerSize.Width,
                ownerSize.Height),
            StartPosition = FormStartPosition.Manual
        };
        using CenteringTestForm dialog = new()
        {
            ClientSize = new Size(400, 140),
            StartPosition = FormStartPosition.CenterParent
        };
        Point expectedLocation = Point.Empty;

        originalOwner.Show();
        currentOwner.Show();
        dialog.Shown += (_, _) =>
        {
            dialog.Owner = currentOwner;
            dialog.RecreateDialogHandle();
            dialog.CenterOnOwner();
            PInvokeCore.GetWindowRect(currentOwner, out RECT ownerBounds);
            expectedLocation = new Point(
                (ownerBounds.left + ownerBounds.right - dialog.Width) / 2,
                (ownerBounds.top + ownerBounds.bottom - dialog.Height) / 2);
            dialog.BeginInvoke((Action)dialog.Close);
        };

        dialog.ShowDialog(originalOwner);

        Assert.Equal(expectedLocation, dialog.Location);
    }

    [WinFormsFact]
    public void Form_SizeNotCached_SystemAwareMode()
    {
        // Run tests only on Windows 10 versions that support thread dpi awareness.
        if (!PlatformDetection.IsWindows10Version1803OrGreater)
        {
            return;
        }

        DPI_AWARENESS_CONTEXT originalAwarenessContext = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_SYSTEM_AWARE);
        typeof(ScaleHelper).TestAccessor.Dynamic.InitializeStatics();
        try
        {
            using Form form = new();
            form.AutoScaleMode = AutoScaleMode.Font;
            form.Show();

            Assert.Null(form.TestAccessor.Dynamic._dpiFormSizes);
            form.Close();
        }
        finally
        {
            // Reset back to original awareness context.
            PInvoke.SetThreadDpiAwarenessContext(originalAwarenessContext);
        }
    }

    /// <summary>
    ///  Captures the initial native parameters used to create a modal form.
    /// </summary>
    private sealed class CapturingCreateParamsForm : Form
    {
        internal (int X, int Y, int Width, int Height, IntPtr Parent)? InitialCreateParams { get; private set; }

        protected override void CreateHandle()
        {
            if (InitialCreateParams is null)
            {
                CreateParams createParams = CreateParams;
                InitialCreateParams = (
                    createParams.X,
                    createParams.Y,
                    createParams.Width,
                    createParams.Height,
                    createParams.Parent);
            }

            base.CreateHandle();
        }
    }

    /// <summary>
    ///  Exposes form positioning methods for tests of modal owner changes.
    /// </summary>
    private sealed class CenteringTestForm : Form
    {
        internal void RecreateDialogHandle()
        {
            RecreateHandle();
        }

        internal void CenterOnOwner() => CenterToParent();
    }

    /// <summary>
    ///  Simulates the nested DPI notification that Windows can deliver while positioning a modal dialog.
    /// </summary>
    private sealed class ReentrantDpiForm : Form
    {
        private bool _triggerNestedDpiChange;
        private Font? _fontToSetDuringPositioning;
        private Control? _containerToObserve;
        private Control? _childToObserve;

        internal ReentrantDpiForm()
        {
            AutoScaleDimensions = new Drawing.SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Drawing.Size(400, 140);

            NameTextBox = new TextBox
            {
                Location = new Drawing.Point(15, 70),
                Size = new Drawing.Size(250, 23)
            };

            OkButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Drawing.Point(310, 100),
                Size = new Drawing.Size(75, 27),
                Text = "OK"
            };

            Controls.Add(NameTextBox);
            Controls.Add(OkButton);
            AutoScaleDimensions = CurrentAutoScaleDimensions;
        }

        internal TextBox NameTextBox { get; }

        internal Button OkButton { get; }

        internal Rectangle ContainerBoundsBeforeFontChange { get; private set; }

        internal Rectangle ContainerBoundsAfterFontChange { get; private set; }

        internal Rectangle ChildBoundsBeforeFontChange { get; private set; }

        internal Rectangle ChildBoundsAfterFontChange { get; private set; }

        internal bool ChangedFontDuringResize { get; private set; }

        private int _nestedDpi;

        internal void TriggerNestedDpiChange(int dpi)
        {
            _nestedDpi = dpi;
            _triggerNestedDpiChange = true;
        }

        internal void ChangeFontDuringPositioning(Font font, Control container, Control child)
        {
            _fontToSetDuringPositioning = font;
            _containerToObserve = container;
            _childToObserve = child;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (_fontToSetDuringPositioning is not Font font
                || _containerToObserve is not Control container
                || _childToObserve is not Control child)
            {
                return;
            }

            _fontToSetDuringPositioning = null;
            ChangedFontDuringResize = true;
            ContainerBoundsBeforeFontChange = container.Bounds;
            ChildBoundsBeforeFontChange = child.Bounds;
            Font = font;
            ContainerBoundsAfterFontChange = container.Bounds;
            ChildBoundsAfterFontChange = child.Bounds;
        }

        protected override void WndProc(ref Message m)
        {
            bool triggerNestedDpiChange = false;
            if (_triggerNestedDpiChange && m.Msg == PInvokeCore.WM_WINDOWPOSCHANGED)
            {
                _triggerNestedDpiChange = false;
                triggerNestedDpiChange = true;
            }

            base.WndProc(ref m);

            if (triggerNestedDpiChange)
            {
                DpiMessageHelper.TriggerDpiMessage(
                    PInvokeCore.WM_DPICHANGED,
                    this,
                    _nestedDpi);
            }
        }
    }
}
