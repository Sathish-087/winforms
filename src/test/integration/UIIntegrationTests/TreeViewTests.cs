// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using System.Windows.Forms.UITests.Input;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32.Graphics.Gdi;

namespace System.Windows.Forms.UITests;

/// <summary>
///  Serializes tests that send input to the interactive desktop.
/// </summary>
[CollectionDefinition(nameof(TreeViewDarkModeTestsCollection), DisableParallelization = true)]
public class TreeViewDarkModeTestsCollection
{
}

/// <summary>
///  Exercises dark-mode TreeView painting with real mouse input.
/// </summary>
[Collection(nameof(TreeViewDarkModeTestsCollection))]
public class TreeViewDarkModeTests
{
    private const int UncheckedStateImage = 1;
    private const int CheckedStateImage = 2;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);

    public static bool IsDarkModeUnavailable =>
        SystemInformation.HighContrast || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    [Fact(SkipWhen = nameof(IsDarkModeUnavailable), Skip = "Requires Windows 11 dark mode without High Contrast.")]
    public async Task TreeView_DarkMode_QuickLabelThenCheckboxClick_DoesNotHighlightBothNodesAsync()
    {
        await Task.Run(RunIsolated, TestContext.Current.CancellationToken);
    }

    private static void RunIsolated()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            Exception? failure = null;
            Thread thread = new(() => failure = Record.Exception(RunScenario)) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The TreeView message loop did not finish.");
            if (failure is not null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        });
    }

    private static void RunScenario()
    {
#pragma warning disable SYSLIB5002 // SystemColorMode is experimental.
        Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore SYSLIB5002
        Application.EnableVisualStyles();
        Assert.True(Application.IsDarkModeEnabled, "This test requires dark mode without High Contrast.");

        Point startingCursor = Cursor.Position;
        using Form form = new()
        {
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterScreen,
            Size = new Size(420, 180),
            TopMost = true
        };
        using PaintTrackingTreeView tree = new() { CheckBoxes = true, Dock = DockStyle.Fill };
        form.Controls.Add(tree);

        Task? exercise = null;
        form.Shown += (_, _) => exercise = ExerciseAsync();
        try
        {
            Application.Run(form);
            Assert.NotNull(exercise);
            exercise.GetAwaiter().GetResult();
        }
        finally
        {
            Cursor.Position = startingCursor;
        }

        async Task ExerciseAsync()
        {
            try
            {
                form.Activate();
                Assert.True(tree.Focus());
                Assert.NotSame(tree.LabelNode, tree.SelectedNode);
                Assert.Equal(UncheckedStateImage, tree.GetCheckBoxStateImageIndex());
                NodeColors baseline = await tree.Baseline.Task.WaitAsync(s_timeout);
                (Point label, Point checkBox) = FindClickPoints(tree);
                Point labelScreen = tree.PointToScreen(label);
                Point checkBoxScreen = tree.PointToScreen(checkBox);
                bool swapped = SystemInformation.MouseButtonsSwapped;
                TimeSpan doubleClickTime = TimeSpan.FromMilliseconds(SystemInformation.DoubleClickTime);
                tree.ArmInput();

                await Task.Run(async () =>
                {
                    MouseSimulator mouse = new InputSimulator().Mouse;
                    MoveCursor(labelScreen);
                    if (swapped)
                    {
                        mouse.RightButtonClick();
                    }
                    else
                    {
                        mouse.LeftButtonClick();
                    }

                    await tree.LabelDispatched.Task.WaitAsync(doubleClickTime);
                    MoveCursor(checkBoxScreen);
                    try
                    {
                        if (swapped)
                        {
                            mouse.RightButtonDown();
                        }
                        else
                        {
                            mouse.LeftButtonDown();
                        }

                        // Release even when the native control never paints the expected state while pressed.
                        await Task.WhenAny(tree.PressedPaint.Task, Task.Delay(s_timeout));
                    }
                    finally
                    {
                        if (swapped)
                        {
                            mouse.RightButtonUp();
                        }
                        else
                        {
                            mouse.LeftButtonUp();
                        }
                    }
                });

                await WaitForIdleAsync();
                Assert.True(tree.SawLabelPress, "The first press did not hit the label node.");
                Assert.True(tree.SawCheckBoxPress, "The second press did not hit the target checkbox.");
                Assert.True(tree.LabelSelectedAtCheckBoxPress, "The first click did not select the label node.");
                Assert.True(
                    tree.SawCheckBoxDoubleClick,
                    "Windows delivered a regular checkbox press, not a double-click.");
                Assert.Equal(CheckedStateImage, tree.GetCheckBoxStateImageIndex());
                Assert.Same(tree.LabelNode, tree.SelectedNode);

                Assert.True(
                    tree.PressedPaint.Task.IsCompletedSuccessfully,
                    $"No paint with the label as caret and the checkbox node drop-highlighted was captured while "
                    + $"pressed. Label paint notifications during dispatch: {tree.LabelPaintCount}; "
                    + $"notifications with the target drop-highlight: {tree.DropHighlightPaintCount}.");
                PressedPaint paint = await tree.PressedPaint.Task;
                Assert.True(
                    paint.WasSelected,
                    "Native painting did not report the caret as selected before WinForms.");
                Assert.NotEqual(baseline.CheckBox, paint.Colors.CheckBox);
                Assert.Equal(baseline.Label, paint.Colors.Label);
                Assert.False(paint.IsSelected, "WinForms left the caret's selected draw state set.");
            }
            finally
            {
                form.Close();
            }
        }
    }

    private static async Task WaitForIdleAsync()
    {
        TaskCompletionSource idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Application.Idle += OnIdle;
        try
        {
            await idle.Task.WaitAsync(s_timeout);
        }
        finally
        {
            Application.Idle -= OnIdle;
        }

        void OnIdle(object? sender, EventArgs e) => idle.TrySetResult();
    }

    private static void MoveCursor(Point point)
    {
        Cursor.Position = point;
        Assert.True(PInvoke.GetCursorPos(out Point actual));
        Assert.Equal(point, actual);
    }

    private static (Point Label, Point CheckBox) FindClickPoints(PaintTrackingTreeView tree)
    {
        Size size = SystemInformation.DoubleClickSize;
        Rectangle labelBounds = tree.LabelNode.Bounds;
        for (int y = labelBounds.Bottom - 1; y >= labelBounds.Top; y--)
        {
            for (int x = labelBounds.Left; x < labelBounds.Right; x++)
            {
                TreeViewHitTestInfo hit = tree.HitTest(x, y);
                if (hit.Node != tree.LabelNode || (hit.Location & TreeViewHitTestLocations.Label) == 0)
                {
                    continue;
                }

                Rectangle candidates = new(x - size.Width / 2, y - size.Height / 2, size.Width, size.Height);
                candidates.Intersect(tree.ClientRectangle);
                for (int targetY = candidates.Top; targetY < candidates.Bottom; targetY++)
                {
                    for (int targetX = candidates.Left; targetX < candidates.Right; targetX++)
                    {
                        hit = tree.HitTest(targetX, targetY);
                        if (hit.Node == tree.CheckBoxNode && (hit.Location & TreeViewHitTestLocations.StateImage) != 0)
                        {
                            return (new Point(x, y), new Point(targetX, targetY));
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException(
            $"No label/checkbox pair fits the system double-click rectangle ({size}).");
    }

    /// <summary>
    ///  Background samples from the native drawing surface for the two nodes.
    /// </summary>
    private readonly record struct NodeColors(Color Label, Color CheckBox);

    /// <summary>
    ///  The pixel samples and caret selection flags for the same native paint.
    /// </summary>
    private readonly record struct PressedPaint(NodeColors Colors, bool WasSelected, bool IsSelected);

    /// <summary>
    ///  Observes native input and paint without changing the TreeView's selection or drop-highlight.
    /// </summary>
    private sealed class PaintTrackingTreeView : TreeView
    {
        private bool _initialized;
        private bool _armed;
        private bool _checkBoxPressed;
        private bool _insideCheckBoxDown;
        private bool _labelPainted;
        private bool _checkBoxPainted;
        private (bool Before, bool After)? _caretSelection;

        public PaintTrackingTreeView()
        {
            LabelNode = Nodes.Add("Selected node");
            CheckBoxNode = Nodes.Add("Checkbox target");
            SelectedNode = Nodes.Add("Initial selection");
            _initialized = true;
        }

        public TreeNode LabelNode { get; }

        public TreeNode CheckBoxNode { get; }

        public TaskCompletionSource<NodeColors> Baseline { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<PressedPaint> PressedPaint { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource LabelDispatched { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool SawLabelPress { get; private set; }

        public bool SawCheckBoxPress { get; private set; }

        public bool LabelSelectedAtCheckBoxPress { get; private set; }

        public bool SawCheckBoxDoubleClick { get; private set; }

        public int LabelPaintCount { get; private set; }

        public int DropHighlightPaintCount { get; private set; }

        public void ArmInput() => _armed = true;

        public int GetCheckBoxStateImageIndex()
        {
            // Native default double-click handling can change the painted checkbox without updating TreeNode.Checked.
            TVITEMW item = new()
            {
                mask = TVITEM_MASK.TVIF_HANDLE | TVITEM_MASK.TVIF_STATE,
                hItem = CheckBoxNode.HTREEITEMInternal,
                stateMask = TREE_VIEW_ITEM_STATE_FLAGS.TVIS_STATEIMAGEMASK
            };

            Assert.Equal(1, (int)PInvokeCore.SendMessage(this, PInvoke.TVM_GETITEMW, 0, ref item));
            return (int)(item.state & TREE_VIEW_ITEM_STATE_FLAGS.TVIS_STATEIMAGEMASK) >> TreeNode.SHIFTVAL;
        }

        /// <inheritdoc/>
        protected override unsafe void WndProc(ref Message m)
        {
            if (_initialized && m.Msg == (int)MessageId.WM_REFLECT_NOTIFY && m.LParam != 0)
            {
                var draw = (NMTVCUSTOMDRAW*)(nint)m.LParam;
                if (draw->nmcd.hdr.code == PInvoke.NM_CUSTOMDRAW)
                {
                    ObservePaint(ref m, draw);
                    return;
                }
            }

            if (_armed && m.Msg is (int)PInvokeCore.WM_LBUTTONDOWN or (int)PInvokeCore.WM_LBUTTONDBLCLK)
            {
                Point point = PARAM.ToPoint(m.LParamInternal);
                TreeViewHitTestInfo hit = HitTest(point.X, point.Y);
                if (hit.Node == LabelNode && (hit.Location & TreeViewHitTestLocations.Label) != 0)
                {
                    SawLabelPress = m.Msg == (int)PInvokeCore.WM_LBUTTONDOWN;
                    base.WndProc(ref m);
                    if (SawLabelPress)
                    {
                        LabelDispatched.TrySetResult();
                    }

                    return;
                }
                else if (SawLabelPress && hit.Node == CheckBoxNode
                    && (hit.Location & TreeViewHitTestLocations.StateImage) != 0)
                {
                    _checkBoxPressed = true;
                    SawCheckBoxPress = true;
                    LabelSelectedAtCheckBoxPress = SelectedNode == LabelNode;
                    SawCheckBoxDoubleClick = m.Msg == (int)PInvokeCore.WM_LBUTTONDBLCLK;
                    _insideCheckBoxDown = true;
                    try
                    {
                        base.WndProc(ref m);
                    }
                    finally
                    {
                        _insideCheckBoxDown = false;
                    }

                    return;
                }
            }

            if (m.Msg == (int)PInvokeCore.WM_LBUTTONUP)
            {
                _checkBoxPressed = false;
            }

            base.WndProc(ref m);
        }

        private unsafe void ObservePaint(ref Message m, NMTVCUSTOMDRAW* draw)
        {
            switch (draw->nmcd.dwDrawStage)
            {
                case NMCUSTOMDRAW_DRAW_STAGE.CDDS_PREPAINT:
                    _labelPainted = false;
                    _checkBoxPainted = false;
                    _caretSelection = null;
                    base.WndProc(ref m);
                    // Request the completed native surface without changing how the items are drawn.
                    m.ResultInternal = (LRESULT)((nint)m.ResultInternal | (nint)PInvoke.CDRF_NOTIFYPOSTPAINT);
                    return;
                case NMCUSTOMDRAW_DRAW_STAGE.CDDS_ITEMPREPAINT:
                    nint item = (nint)draw->nmcd.dwItemSpec;
                    bool isLabel = item == LabelNode.Handle;
                    _labelPainted |= isLabel;
                    _checkBoxPainted |= item == CheckBoxNode.Handle;
                    bool observeCaret = _insideCheckBoxDown && _checkBoxPressed && isLabel;
                    const NMCUSTOMDRAW_DRAW_STATE_FLAGS Selected = NMCUSTOMDRAW_DRAW_STATE_FLAGS.CDIS_SELECTED;
                    bool wasSelected = (draw->nmcd.uItemState & Selected) != 0;
                    base.WndProc(ref m);
                    if (observeCaret)
                    {
                        LabelPaintCount++;
                        nint caret = PInvokeCore.SendMessage(
                            this, PInvoke.TVM_GETNEXTITEM, (WPARAM)PInvoke.TVGN_CARET);
                        nint drop = PInvokeCore.SendMessage(
                            this, PInvoke.TVM_GETNEXTITEM, (WPARAM)PInvoke.TVGN_DROPHILITE);
                        if (caret == LabelNode.Handle && drop == CheckBoxNode.Handle)
                        {
                            DropHighlightPaintCount++;
                            _caretSelection = (wasSelected, (draw->nmcd.uItemState & Selected) != 0);
                        }
                    }

                    return;
                case NMCUSTOMDRAW_DRAW_STAGE.CDDS_POSTPAINT:
                    if (_labelPainted && _checkBoxPainted)
                    {
                        if (!Baseline.Task.IsCompleted && !_armed && CaptureNodeColors(draw->nmcd.hdc) is { } baseline)
                        {
                            Baseline.TrySetResult(baseline);
                        }
                        else if (_insideCheckBoxDown && _checkBoxPressed && !PressedPaint.Task.IsCompleted
                            && _caretSelection is { } selection && CaptureNodeColors(draw->nmcd.hdc) is { } colors)
                        {
                            PressedPaint.TrySetResult(new PressedPaint(colors, selection.Before, selection.After));
                        }
                    }

                    break;
            }

            base.WndProc(ref m);
        }

        private NodeColors? CaptureNodeColors(HDC source)
        {
            Rectangle label = LabelNode.Bounds;
            Rectangle checkBox = CheckBoxNode.Bounds;
            if (label.IsEmpty || checkBox.IsEmpty)
            {
                return null;
            }

            using Bitmap bitmap = new(2, 1, PixelFormat.Format24bppRgb);
            using Graphics graphics = Graphics.FromImage(bitmap);
            HDC target = (HDC)graphics.GetHdc();
            try
            {
                if (!PInvokeCore.BitBlt(
                    target, 0, 0, 1, 1, source, label.Left + 1, label.Top + 2, ROP_CODE.SRCCOPY)
                    || !PInvokeCore.BitBlt(
                        target, 1, 0, 1, 1, source, checkBox.Left + 1, checkBox.Top + 2, ROP_CODE.SRCCOPY))
                {
                    return null;
                }
            }
            finally
            {
                graphics.ReleaseHdc((nint)target);
            }

            return new NodeColors(bitmap.GetPixel(0, 0), bitmap.GetPixel(1, 0));
        }
    }
}
