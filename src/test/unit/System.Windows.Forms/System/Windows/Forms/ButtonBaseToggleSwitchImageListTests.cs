// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class ButtonBaseToggleSwitchImageListTests
{
    private enum ImageListMutation
    {
        SetImageIndex,
        SetImageKey,
        SetInvalidImageKey,
        ReplaceImageList,
        RemoveSelectedImage,
        DetachImageList
    }

    public static IEnumerable<object[]> ToggleSwitchControlRelationAndRtlTestData()
    {
        TextImageRelation[] relations =
        [
            TextImageRelation.ImageAboveText,
            TextImageRelation.TextAboveImage,
            TextImageRelation.ImageBeforeText,
            TextImageRelation.TextBeforeImage
        ];

        foreach (bool radioButton in new[] { false, true })
        {
            foreach (TextImageRelation relation in relations)
            {
                yield return [radioButton, relation, RightToLeft.No];
                yield return [radioButton, relation, RightToLeft.Yes];
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageIndexChangedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.SetImageIndex);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_EmptyImageKeyChangedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.SetImageKey);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_InvalidImageKeyChangedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.SetInvalidImageKey);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageListReplacedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.ReplaceImageList);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_SelectedImageRemovedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.RemoveSelectedImage);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageListDetachedAfterLayout_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
        => VerifyImageListMutationAfterLayout(
            radioButton,
            relation,
            rightToLeft,
            ImageListMutation.DetachImageList);

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageAddedToAttachedEmptyImageList_ResizesAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap source = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Magenta);
        }

        using ImageList imageList = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = source.Size };
        using ButtonBase control = CreateToggleSwitch(radioButton, relation, rightToLeft);
        control.ImageList = imageList;
        control.ImageKey = "sample";

        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.CreateControl();
        Size initialSize = control.Size;
        using Image initialImage = control.Image;
        Assert.Null(initialImage);
        int invalidatedCallCount = 0;
        control.Invalidated += (_, _) => invalidatedCallCount++;
        control.Invalidate();
        control.Update();
        int invalidatedCallCountBeforeMutation = invalidatedCallCount;

        imageList.Images.Add("sample", source);
        control.Update();

        Assert.True(
            invalidatedCallCount > invalidatedCallCountBeforeMutation,
            "Adding the selected image should invalidate the control.");
        using Image selectedImage = control.Image;
        AssertImageAndCaptionRender(control, relation, rightToLeft, source.Size);
        Assert.NotNull(selectedImage);
        Assert.True(control.Width > initialSize.Width || control.Height > initialSize.Height);
        Assert.Equal(control.GetPreferredSize(Size.Empty), control.Size);
    }

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageKeyThenImageIndex_SelectsImageAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
    {
        VerifyImageIndexerSwitch(radioButton, relation, rightToLeft, useKeyFirst: true);
    }

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_ImageIndexThenImageKey_SelectsImageAndRendersCorrectly(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
    {
        VerifyImageIndexerSwitch(radioButton, relation, rightToLeft, useKeyFirst: false);
    }

    [WinFormsTheory]
    [MemberData(nameof(ToggleSwitchControlRelationAndRtlTestData))]
    public void ToggleSwitch_AutoSize_DisposingImageList_DetachesAndRepaints(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap source = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Magenta);
        }

        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, relation, rightToLeft);
        using ButtonBase textOnlyControl = CreateToggleSwitch(radioButton, relation, rightToLeft);
        Size textOnlySize = textOnlyControl.GetPreferredSize(Size.Empty);
        control.ImageList = imageList;
        control.ImageKey = "sample";

        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.CreateControl();
        Size initialSize = control.Size;
        Assert.True(initialSize.Width > textOnlySize.Width || initialSize.Height > textOnlySize.Height);
        int invalidatedCallCount = 0;
        control.Invalidated += (_, _) => invalidatedCallCount++;
        control.Invalidate();
        control.Update();
        int invalidatedCallCountBeforeDispose = invalidatedCallCount;

        imageList.Dispose();
        control.Update();

        Assert.Null(control.ImageList);
        using Image imageAfterDispose = control.Image;
        Assert.Null(imageAfterDispose);
        Assert.True(
            invalidatedCallCount > invalidatedCallCountBeforeDispose,
            "Disposing the list should invalidate the control.");
        AssertImageAndCaptionRender(control, relation, rightToLeft, expectedImageSize: null);
        Assert.Equal(textOnlySize, control.GetPreferredSize(Size.Empty));
        Assert.Equal(textOnlySize, control.Size);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_AutoSize_ImageListOverlay_RemainsExcludedFromPreferredSize(bool radioButton)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap source = new(48, 48);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Magenta);
        }

        using ImageList imageList = CreateImageList(48, source);
        using ButtonBase control = CreateToggleSwitch(
            radioButton,
            TextImageRelation.Overlay,
            RightToLeft.No);
        using ButtonBase textOnlyControl = CreateToggleSwitch(
            radioButton,
            TextImageRelation.Overlay,
            RightToLeft.No);
        control.ImageList = imageList;
        control.ImageKey = "sample";

        Size preferredSize = control.GetPreferredSize(Size.Empty);
        Size textOnlyPreferredSize = textOnlyControl.GetPreferredSize(Size.Empty);
        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.CreateControl();

        using Image selectedImage = control.Image;
        AssertImageAndCaptionRender(control, TextImageRelation.Overlay, RightToLeft.No, imageList.ImageSize);
        Assert.Equal(textOnlyPreferredSize, preferredSize);
        Assert.Equal(preferredSize, control.Size);
        Assert.NotNull(selectedImage);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_PreferredSize_ImageList_DoesNotCreateHandles(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.ImageList = imageList;
        control.ImageKey = "sample";

        Size preferredSize = control.GetPreferredSize(Size.Empty);

        Assert.True(preferredSize.Width > imageList.ImageSize.Width);
        Assert.False(control.IsHandleCreated);
        Assert.False(imageList.HandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_PreferredSize_ImageSizeChangedBeforeHandleCreation_UpdatesSize(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.ImageList = imageList;
        control.ImageKey = "sample";
        Size initialSize = control.GetPreferredSize(Size.Empty);
        Assert.False(control.IsHandleCreated);
        Assert.False(imageList.HandleCreated);

        imageList.ImageSize = new Size(96, 96);

        Assert.True(imageList.Images.Count == 1);
        Assert.False(imageList.HandleCreated);
        Size preferredSize = control.GetPreferredSize(Size.Empty);
        Assert.Equal(initialSize.Width + 72, preferredSize.Width);
        Assert.True(preferredSize.Height >= 96);
        Assert.False(control.IsHandleCreated);
        Assert.False(imageList.HandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ToggleSwitch_ImageSizeChangedBeforeHandleCreation_UpdatesLayoutWhenAutoSized(
        bool radioButton,
        bool autoSize)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.AutoSize = autoSize;
        control.ImageList = imageList;
        control.ImageIndex = 0;
        using Panel parent = new();
        parent.Controls.Add(control);
        Size initialSize = control.Size;
        Size initialPreferredSize = control.GetPreferredSize(Size.Empty);
        int imageLayoutCount = 0;
        parent.Layout += (_, e) =>
        {
            if (e.AffectedControl == control && e.AffectedProperty == nameof(control.Image))
            {
                imageLayoutCount++;
            }
        };
        Assert.False(control.IsHandleCreated);
        Assert.False(imageList.HandleCreated);

        imageList.ImageSize = new Size(96, 96);

        Size preferredSize = control.GetPreferredSize(Size.Empty);
        Assert.Equal(initialPreferredSize.Width + 72, preferredSize.Width);
        Assert.Equal(autoSize ? preferredSize : initialSize, control.Size);
        Assert.Equal(autoSize ? 1 : 0, imageLayoutCount);
        Assert.False(control.IsHandleCreated);
        Assert.False(imageList.HandleCreated);

        imageList.ImageSize = new Size(96, 96);
        Assert.Equal(autoSize ? 1 : 0, imageLayoutCount);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_PreferredSize_ImageIndexBeyondList_UsesLastImageSize(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.ImageList = imageList;
        control.ImageIndex = 0;
        Size expectedSize = control.GetPreferredSize(Size.Empty);

        control.ImageIndex = 5;

        Assert.Equal(0, control.ImageIndex);
        Assert.Equal(expectedSize, control.GetPreferredSize(Size.Empty));
        Assert.False(imageList.HandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_ImageList_ReplacedListChangesDoNotAffectControl(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList oldList = CreateImageList(24, source);
        using ImageList currentList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.ImageList = oldList;
        control.ImageKey = "sample";
        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.ImageList = currentList;
        control.Update();
        Size initialSize = control.Size;
        int invalidatedCount = 0;
        control.Invalidated += (_, _) => invalidatedCount++;

        oldList.Images.RemoveByKey("sample");
        oldList.Dispose();

        Assert.Same(currentList, control.ImageList);
        Assert.Equal(initialSize, control.Size);
        Assert.Equal(0, invalidatedCount);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_ImageIndexChanged_AutoSizeFalse_UpdatesPreferredSizeWithoutResizing(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.AutoSize = false;
        control.Size = new Size(200, 80);
        control.ImageList = imageList;
        control.ImageIndex = -1;
        Size initialPreferredSize = control.GetPreferredSize(Size.Empty);
        Size initialSize = control.Size;

        control.ImageIndex = 0;

        Assert.True(control.GetPreferredSize(Size.Empty).Width > initialPreferredSize.Width);
        Assert.Equal(initialSize, control.Size);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_ImageList_RecreatedAfterLayout_UpdatesSize(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        using ButtonBase textOnlyControl = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        Size textOnlySize = textOnlyControl.GetPreferredSize(Size.Empty);
        control.ImageList = imageList;
        control.ImageIndex = 0;
        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        Assert.NotEqual(IntPtr.Zero, imageList.Handle);
        Assert.True(control.Width > textOnlySize.Width);

        imageList.ImageSize = new Size(48, 48);

        Assert.Empty(imageList.Images);
        Assert.Null(control.Image);
        Assert.Equal(textOnlySize, control.GetPreferredSize(Size.Empty));
        Assert.Equal(textOnlySize, control.Size);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_ImageSetAfterImageList_UpdatesLayoutOnce(bool radioButton)
    {
        using Bitmap source = new(24, 24);
        using Bitmap replacement = new(48, 48);
        using ImageList imageList = CreateImageList(24, source);
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        control.ImageList = imageList;
        control.ImageKey = "sample";
        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        int imageLayoutCount = 0;
        parent.Layout += (_, e) =>
        {
            if (e.AffectedControl == control && e.AffectedProperty == nameof(control.Image))
            {
                imageLayoutCount++;
            }
        };

        control.Image = replacement;

        Assert.Equal(1, imageLayoutCount);
        Assert.Same(replacement, control.Image);
        Assert.Null(control.ImageList);
        Assert.Equal(control.GetPreferredSize(Size.Empty), control.Size);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ToggleSwitch_ImageListChanged_ClassicOrThreeState_DoesNotInvalidate(bool radioButton, bool threeState)
    {
        using Bitmap source = new(24, 24);
        using ImageList imageList = new() { ImageSize = source.Size };
        using ButtonBase control = CreateToggleSwitch(radioButton, TextImageRelation.ImageBeforeText, RightToLeft.No);
        if (threeState)
        {
            ((CheckBox)control).ThreeState = true;
        }
        else
        {
            control.VisualStylesMode = VisualStylesMode.Classic;
        }

        control.ImageList = imageList;
        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.Update();
        int invalidatedCount = 0;
        control.Invalidated += (_, _) => invalidatedCount++;

        imageList.Images.Add(source);

        Assert.Equal(0, invalidatedCount);
    }

    private static void VerifyImageIndexerSwitch(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        bool useKeyFirst)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap source = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Magenta);
        }

        using Bitmap alternateSource = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(alternateSource))
        {
            graphics.Clear(Color.Cyan);
        }

        using ImageList imageList = CreateImageList(24, source);
        imageList.Images.Add("other", alternateSource);
        using ButtonBase control = CreateToggleSwitch(radioButton, relation, rightToLeft);
        control.ImageList = imageList;
        if (useKeyFirst)
        {
            control.ImageKey = "other";
        }
        else
        {
            control.ImageIndex = 0;
        }

        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.CreateControl();
        Size initialSize = control.Size;
        AssertImageAndCaptionRender(
            control,
            relation,
            rightToLeft,
            imageList.ImageSize,
            useKeyFirst ? Color.Cyan : Color.Magenta);
        int invalidatedCallCount = 0;
        control.Invalidated += (_, _) => invalidatedCallCount++;
        control.Invalidate();
        control.Update();
        int invalidatedCallCountBeforeMutation = invalidatedCallCount;

        if (useKeyFirst)
        {
            control.ImageIndex = 0;
            Assert.Equal(string.Empty, control.ImageKey);
        }
        else
        {
            control.ImageKey = "other";
            Assert.Equal(-1, control.ImageIndex);
        }

        control.Update();
        Assert.True(
            invalidatedCallCount > invalidatedCallCountBeforeMutation,
            "Changing the image selector should invalidate the control.");
        using Image selectedImage = control.Image;
        AssertImageAndCaptionRender(
            control,
            relation,
            rightToLeft,
            imageList.ImageSize,
            useKeyFirst ? Color.Magenta : Color.Cyan);
        Assert.NotNull(selectedImage);
        Assert.Equal(initialSize, control.Size);
        Assert.Equal(initialSize, control.GetPreferredSize(Size.Empty));
    }

    private static void VerifyImageListMutationAfterLayout(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        ImageListMutation mutation)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap smallSource = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(smallSource))
        {
            graphics.Clear(Color.Magenta);
        }

        using Bitmap largeSource = new(96, 96);
        using (Graphics graphics = Graphics.FromImage(largeSource))
        {
            graphics.Clear(Color.Magenta);
        }

        using Bitmap alternateSource = new(24, 24);
        using (Graphics graphics = Graphics.FromImage(alternateSource))
        {
            graphics.Clear(Color.Cyan);
        }

        using ImageList initialImageList = CreateImageList(24, smallSource);
        if (mutation == ImageListMutation.RemoveSelectedImage)
        {
            initialImageList.Images.Add("other", alternateSource);
        }

        using ImageList replacementImageList = CreateImageList(96, largeSource);
        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.AutoSize = true;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.RightToLeft = rightToLeft;
        control.ImageList = initialImageList;
        control.Text = "Toggle sample text";
        control.TextImageRelation = relation;

        using ButtonBase textOnlyControl = CreateToggleSwitch(radioButton, relation, rightToLeft);
        Size textOnlySize = textOnlyControl.GetPreferredSize(Size.Empty);

        switch (mutation)
        {
            case ImageListMutation.SetImageIndex:
                control.ImageIndex = -1;
                break;
            case ImageListMutation.SetImageKey:
                control.ImageKey = string.Empty;
                break;
            case ImageListMutation.SetInvalidImageKey:
                control.ImageKey = "missing";
                break;
            default:
                control.ImageKey = "sample";
                break;
        }

        using Form parent = new();
        parent.Controls.Add(control);
        parent.Show();
        control.CreateControl();

        Assert.True(control.IsHandleCreated);
        Size initialSize = control.Size;
        bool initiallyHasImage = mutation is not ImageListMutation.SetImageIndex
            and not ImageListMutation.SetImageKey
            and not ImageListMutation.SetInvalidImageKey;
        using Image initialImage = control.Image;
        Assert.Equal(initiallyHasImage, initialImage is not null);
        if (mutation is ImageListMutation.RemoveSelectedImage or ImageListMutation.DetachImageList)
        {
            Assert.True(initialSize.Width > textOnlySize.Width || initialSize.Height > textOnlySize.Height);
        }

        int invalidatedCallCount = 0;
        control.Invalidated += (_, _) => invalidatedCallCount++;
        control.Invalidate();
        control.Update();
        int invalidatedCallCountBeforeMutation = invalidatedCallCount;
        List<string> failures = [];

        switch (mutation)
        {
            case ImageListMutation.SetImageIndex:
                control.ImageIndex = 0;
                break;
            case ImageListMutation.SetImageKey:
            case ImageListMutation.SetInvalidImageKey:
                control.ImageKey = "sample";
                break;
            case ImageListMutation.ReplaceImageList:
                control.ImageList = replacementImageList;
                break;
            case ImageListMutation.RemoveSelectedImage:
                initialImageList.Images.RemoveByKey("sample");
                break;
            case ImageListMutation.DetachImageList:
                control.ImageList = null;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mutation));
        }

        if (invalidatedCallCount == invalidatedCallCountBeforeMutation)
        {
            failures.Add(
                $"The {mutation} mutation did not invalidate the {control.GetType().Name} "
                + $"for repaint with {relation}.");
        }

        control.Update();
        using Image selectedImage = control.Image;
        if (mutation == ImageListMutation.RemoveSelectedImage)
        {
            Assert.Same(initialImageList, control.ImageList);
            Assert.True(initialImageList.Images.ContainsKey("other"));
        }
        else if (mutation == ImageListMutation.DetachImageList)
        {
            Assert.Null(control.ImageList);
        }

        bool expectImage = mutation is not ImageListMutation.RemoveSelectedImage
            and not ImageListMutation.DetachImageList;
        Size expectedImageSize = mutation == ImageListMutation.ReplaceImageList
            ? replacementImageList.ImageSize
            : initialImageList.ImageSize;

        if (expectImage != (selectedImage is not null))
        {
            failures.Add($"Expected image presence {expectImage}, actual {selectedImage is not null}.");
        }

        if (selectedImage is not null)
        {
            if (selectedImage.Size != expectedImageSize)
            {
                failures.Add($"Expected image size {expectedImageSize}, actual {selectedImage.Size}.");
            }
        }

        Size preferredSize = control.GetPreferredSize(Size.Empty);

        if (expectImage)
        {
            if (preferredSize != control.Size)
            {
                failures.Add($"Actual size {control.Size} does not match preferred size {preferredSize}.");
            }

            if (control.Size.Height < expectedImageSize.Height)
            {
                failures.Add($"AutoSize {control.Size} does not fit the {expectedImageSize} image.");
            }

            if (control.Size.Width <= initialSize.Width && control.Size.Height <= initialSize.Height)
            {
                failures.Add($"AutoSize did not grow from {initialSize} after selecting an image.");
            }
        }
        else
        {
            if (preferredSize != textOnlySize)
            {
                failures.Add($"Preferred size {preferredSize} does not match text-only size {textOnlySize}.");
            }

            if (control.Size != textOnlySize)
            {
                failures.Add($"Actual size {control.Size} does not match text-only size {textOnlySize}.");
            }
        }

        AssertImageAndCaptionRender(
            control,
            relation,
            rightToLeft,
            expectImage ? expectedImageSize : null);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static ButtonBase CreateToggleSwitch(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft)
    {
        ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.AutoSize = true;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.RightToLeft = rightToLeft;
        control.Text = "Toggle sample text";
        control.TextImageRelation = relation;
        return control;
    }

    private static void AssertImageAndCaptionRender(
        ButtonBase control,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        Size? expectedImageSize,
        Color? expectedImageColor = null)
    {
        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Color imageColor = expectedImageColor ?? Color.Magenta;
        Rectangle imageBounds = GetPixelBounds(rendered, imageColor, control.ClientRectangle);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        ContentAlignment checkAlign = control switch
        {
            CheckBox checkBox => checkBox.RtlTranslatedCheckAlign,
            RadioButton radio => radio.RtlTranslatedCheckAlign,
            _ => ContentAlignment.MiddleLeft
        };
        Rectangle textArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            checkAlign,
            metrics);
        Rectangle visibleTextArea = Rectangle.Intersect(textArea, control.ClientRectangle);
        Rectangle textBounds = GetPixelBounds(rendered, Color.Black, visibleTextArea);

        Assert.False(textBounds.IsEmpty, "The caption should remain visible.");
        if (relation != TextImageRelation.Overlay)
        {
            Assert.True(
                CheckBoxToggleSwitchTests.HasCompleteCaption(control, rendered, textArea, out string captionDiagnostic),
                captionDiagnostic);
        }

        if (expectedImageSize is null)
        {
            Assert.True(imageBounds.IsEmpty, $"Unexpected image remained visible at {imageBounds}.");
            Assert.Equal(0, CountPixels(rendered, Color.Cyan));
            return;
        }

        Assert.False(imageBounds.IsEmpty, "The selected ImageList image should be visible.");
        if (relation == TextImageRelation.Overlay)
        {
            Assert.True(CountPixels(rendered, imageColor) > 0);
            return;
        }

        Assert.Equal(expectedImageSize.Value.Width * expectedImageSize.Value.Height, CountPixels(rendered, imageColor));
        Assert.Equal(0, CountPixels(rendered, imageColor == Color.Magenta ? Color.Cyan : Color.Magenta));
        TextImageRelation effectiveRelation = rightToLeft == RightToLeft.Yes
            ? relation switch
            {
                TextImageRelation.ImageBeforeText => TextImageRelation.TextBeforeImage,
                TextImageRelation.TextBeforeImage => TextImageRelation.ImageBeforeText,
                _ => relation
            }
            : relation;

        Assert.True(
            effectiveRelation switch
            {
                TextImageRelation.ImageAboveText => imageBounds.Bottom <= textBounds.Top,
                TextImageRelation.TextAboveImage => textBounds.Bottom <= imageBounds.Top,
                TextImageRelation.ImageBeforeText => imageBounds.Right <= textBounds.Left,
                TextImageRelation.TextBeforeImage => textBounds.Right <= imageBounds.Left,
                _ => false
            },
            $"Image {imageBounds} and text {textBounds} do not follow {effectiveRelation}.");
    }

    private static Rectangle GetPixelBounds(Bitmap bitmap, Color color, Rectangle bounds)
    {
        int left = bounds.Right;
        int top = bounds.Bottom;
        int right = bounds.Left;
        int bottom = bounds.Top;

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == color.ToArgb())
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x + 1);
                    bottom = Math.Max(bottom, y + 1);
                }
            }
        }

        return left == bounds.Right ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right, bottom);
    }

    private static int CountPixels(Bitmap bitmap, Color color)
    {
        int count = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == color.ToArgb())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static ImageList CreateImageList(int imageSize, Image image)
    {
        ImageList imageList = new()
        {
            ColorDepth = ColorDepth.Depth32Bit,
            ImageSize = new Size(imageSize, imageSize)
        };
        imageList.Images.Add("sample", image);
        return imageList;
    }
}
