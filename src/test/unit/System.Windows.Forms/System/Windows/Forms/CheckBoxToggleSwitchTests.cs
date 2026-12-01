// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

// Behavioral tests for the modern toggle-switch CheckBox (Appearance.ToggleSwitch + VisualStylesMode.Net11).
// These cover public behavior and the shared metrics without depending on pixel-level rendering details.
public class CheckBoxToggleSwitchTests
{
    private const int LeftMouseButtonKeyState = 0x0001;

    internal static bool HasCompleteCaption(
        ButtonBase control,
        Bitmap rendered,
        Rectangle textArea,
        out string diagnostic)
    {
        using ButtonBase referenceControl = control switch
        {
            CheckBox checkBox => new CheckBox
            {
                Appearance = Appearance.ToggleSwitch,
                CheckAlign = checkBox.CheckAlign
            },
            RadioButton radioButton => new RadioButton
            {
                Appearance = Appearance.ToggleSwitch,
                CheckAlign = radioButton.CheckAlign
            },
            _ => throw new ArgumentException("Expected a CheckBox or RadioButton.", nameof(control))
        };
        referenceControl.VisualStylesMode = control.VisualStylesMode;
        referenceControl.FlatStyle = control.FlatStyle;
        referenceControl.BackColor = Color.White;
        referenceControl.ForeColor = Color.Black;
        referenceControl.Font = control.Font;
        referenceControl.RightToLeft = control.RightToLeft;
        referenceControl.Text = control.Text;
        referenceControl.TextAlign = control.TextAlign;
        referenceControl.UseMnemonic = control.UseMnemonic;
        referenceControl.Size = new Size(450, 100);
        using Bitmap reference = new(referenceControl.Width, referenceControl.Height);
        referenceControl.DrawToBitmap(reference, referenceControl.ClientRectangle);
        Rendering.CheckBox.ToggleSwitchMetrics referenceMetrics =
            Rendering.CheckBox.ToggleSwitchMetrics.Create(referenceControl);
        ContentAlignment referenceCheckAlign = referenceControl is CheckBox referenceCheckBox
            ? referenceCheckBox.RtlTranslatedCheckAlign
            : ((RadioButton)referenceControl).RtlTranslatedCheckAlign;
        Rectangle referenceTextArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            referenceControl,
            referenceCheckAlign,
            referenceMetrics);

        static Rectangle GetBlackPixelBounds(Bitmap bitmap, Rectangle bounds)
        {
            int left = bounds.Right;
            int top = bounds.Bottom;
            int right = bounds.Left;
            int bottom = bounds.Top;
            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                for (int x = bounds.Left; x < bounds.Right; x++)
                {
                    if (bitmap.GetPixel(x, y).ToArgb() == Color.Black.ToArgb())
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

        Rectangle actualBounds = GetBlackPixelBounds(rendered, Rectangle.Intersect(textArea, control.ClientRectangle));
        Rectangle expectedBounds = GetBlackPixelBounds(reference, referenceTextArea);
        if (actualBounds.IsEmpty || actualBounds.Size != expectedBounds.Size)
        {
            diagnostic = $"Actual glyph bounds {actualBounds}; expected {expectedBounds}.";
            return false;
        }

        Point offset = new(actualBounds.X - expectedBounds.X, actualBounds.Y - expectedBounds.Y);
        for (int y = referenceTextArea.Top; y < referenceTextArea.Bottom; y++)
        {
            for (int x = referenceTextArea.Left; x < referenceTextArea.Right; x++)
            {
                Color expectedPixel = reference.GetPixel(x, y);
                bool isBackground = expectedPixel.ToArgb() == Color.White.ToArgb();
                if (isBackground && !expectedBounds.Contains(x, y))
                {
                    continue;
                }

                int actualX = x + offset.X;
                int actualY = y + offset.Y;
                if (!textArea.Contains(actualX, actualY)
                    || !control.ClientRectangle.Contains(actualX, actualY))
                {
                    if (isBackground)
                    {
                        continue;
                    }

                    diagnostic = $"Caption pixel ({x}, {y}) is outside the actual text area.";
                    return false;
                }

                Color actualPixel = rendered.GetPixel(actualX, actualY);
                if (actualPixel.ToArgb() != expectedPixel.ToArgb())
                {
                    diagnostic = $"Caption pixel ({x}, {y}) differs: expected {expectedPixel}, actual {actualPixel}.";
                    return false;
                }
            }
        }

        diagnostic = $"Caption pixels matched within {actualBounds.Size} glyph bounds.";
        return true;
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleSwitch_ImageBeforeText_WithSpace_RendersFullCaption(bool radioButton)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(16, 11);
        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.Size = new Size(450, 80);
        control.Image = image;
        control.Text = "Toggle caption";
        control.TextImageRelation = TextImageRelation.ImageBeforeText;
        using Bitmap rendered = new(control.Width, control.Height);

        control.DrawToBitmap(rendered, control.ClientRectangle);

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        Rectangle textArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            ContentAlignment.MiddleLeft,
            metrics);
        Assert.True(
            HasCompleteCaption(control, rendered, textArea, out string diagnostic),
            diagnostic);
    }

    [WinFormsTheory]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, false)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, false)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, false)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, false)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, false)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, false)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, false)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, false)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, true)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, true)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, true)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, true)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, true)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, true)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, true)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, true)]
    public void ToggleSwitch_ConstrainedWidth_ClipsImageAndRendersFullCaption(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        bool useImageList)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(240, 200);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Magenta);
        }

        using ImageList imageList = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = image.Size };
        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.AutoSize = false;
        control.Size = new Size(220, 60);
        control.RightToLeft = rightToLeft;
        control.Text = "Toggle caption";
        control.TextAlign = ContentAlignment.MiddleCenter;
        control.ImageAlign = ContentAlignment.MiddleCenter;
        control.TextImageRelation = relation;
        if (useImageList)
        {
            imageList.Images.Add(image);
            control.ImageList = imageList;
            control.ImageIndex = 0;
        }
        else
        {
            control.Image = image;
        }

        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        ContentAlignment checkAlign = control is CheckBox checkBox
            ? checkBox.RtlTranslatedCheckAlign
            : ((RadioButton)control).RtlTranslatedCheckAlign;
        Rectangle contentArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            checkAlign,
            metrics);
        Assert.True(HasCompleteCaption(control, rendered, contentArea, out string diagnostic), diagnostic);

        Rectangle imageBounds = Rectangle.Empty;
        Rectangle captionBounds = Rectangle.Empty;
        for (int y = contentArea.Top; y < contentArea.Bottom; y++)
        {
            for (int x = contentArea.Left; x < contentArea.Right; x++)
            {
                int pixel = rendered.GetPixel(x, y).ToArgb();
                Rectangle pixelBounds = new(x, y, 1, 1);
                if (pixel == Color.Magenta.ToArgb())
                {
                    imageBounds = imageBounds.IsEmpty ? pixelBounds : Rectangle.Union(imageBounds, pixelBounds);
                }
                else if (pixel == Color.Black.ToArgb())
                {
                    captionBounds = captionBounds.IsEmpty ? pixelBounds : Rectangle.Union(captionBounds, pixelBounds);
                }
            }
        }

        Assert.False(imageBounds.IsEmpty);
        Assert.True(imageBounds.Width < image.Width);
        bool imageBeforeText = relation == TextImageRelation.ImageBeforeText;
        if (rightToLeft == RightToLeft.Yes)
        {
            imageBeforeText = !imageBeforeText;
        }

        Assert.True(
            imageBeforeText ? imageBounds.Right <= captionBounds.Left : captionBounds.Right <= imageBounds.Left,
            $"Image {imageBounds} and caption {captionBounds} are not in the expected order.");
    }

    [WinFormsTheory]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, 0)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, 0)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, 0)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, 0)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 0)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 0)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 0)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 0)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, 1)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, 1)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, 1)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, 1)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 1)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 1)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 1)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 1)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, 2)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, 2)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, 2)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, 2)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 2)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 2)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 2)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 2)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, 3)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, 3)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, 3)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, 3)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 3)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 3)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, 3)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, 3)]
    public void ToggleSwitch_CaptionFitsContentWidth_WithLargeImage_RendersFullCaption(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        int extraWidth)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(240, 200);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Magenta);
        }

        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.AutoSize = false;
        control.Size = new Size(450, 60);
        control.RightToLeft = rightToLeft;
        control.Text = "Toggle caption";
        control.TextAlign = ContentAlignment.MiddleCenter;
        control.ImageAlign = ContentAlignment.MiddleCenter;
        control.TextImageRelation = relation;
        control.Image = image;

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        ContentAlignment checkAlign = control is CheckBox checkBox
            ? checkBox.RtlTranslatedCheckAlign
            : ((RadioButton)control).RtlTranslatedCheckAlign;
        TextFormatFlags flags = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextFormatFlags(control);
        Size textSize = Rendering.CheckBox.AnimatedToggleSwitchRenderer.MeasureText(control, flags);
        Rectangle contentArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            checkAlign,
            metrics);
        control.Width += textSize.Width + extraWidth - contentArea.Width;
        contentArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(control, checkAlign, metrics);
        Assert.Equal(textSize.Width + extraWidth, contentArea.Width);

        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Assert.True(HasCompleteCaption(control, rendered, contentArea, out string diagnostic), diagnostic);
        if (extraWidth > 0)
        {
            bool imageVisible = false;
            for (int y = contentArea.Top; y < contentArea.Bottom && !imageVisible; y++)
            {
                for (int x = contentArea.Left; x < contentArea.Right; x++)
                {
                    if (rendered.GetPixel(x, y).ToArgb() == Color.Magenta.ToArgb())
                    {
                        imageVisible = true;
                        break;
                    }
                }
            }

            Assert.True(imageVisible, "The image should remain visible when there is room for it.");
        }
    }

    [WinFormsTheory]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, false)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, false)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, false)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, false)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, false)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, false)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, false)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, false)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.No, true)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.No, true)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.No, true)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.No, true)]
    [InlineData(false, TextImageRelation.ImageBeforeText, RightToLeft.Yes, true)]
    [InlineData(false, TextImageRelation.TextBeforeImage, RightToLeft.Yes, true)]
    [InlineData(true, TextImageRelation.ImageBeforeText, RightToLeft.Yes, true)]
    [InlineData(true, TextImageRelation.TextBeforeImage, RightToLeft.Yes, true)]
    public void ToggleSwitch_HorizontalImageText_ReservesSpacing(
        bool radioButton,
        TextImageRelation relation,
        RightToLeft rightToLeft,
        bool autoSize)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(240, 32);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Magenta);
        }

        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.Size = new Size(220, 60);
        control.RightToLeft = rightToLeft;
        control.Text = "Toggle caption";
        control.TextAlign = ContentAlignment.MiddleCenter;
        control.ImageAlign = ContentAlignment.MiddleCenter;
        control.TextImageRelation = relation;
        Size textOnlyPreferredSize = control.GetPreferredSize(Size.Empty);
        control.Image = image;
        using Form parent = new();
        if (autoSize)
        {
            control.AutoSize = true;
            parent.Controls.Add(control);
            parent.CreateControl();
            control.CreateControl();
            Assert.Equal(textOnlyPreferredSize.Width + image.Width + 2, control.Width);
        }

        TextFormatFlags flags = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextFormatFlags(control);
        Size textSize = Rendering.CheckBox.AnimatedToggleSwitchRenderer.MeasureText(control, flags);
        using Bitmap reference = new(textSize.Width, textSize.Height);
        using (Graphics graphics = Graphics.FromImage(reference))
        {
            graphics.Clear(Color.White);
            TextRenderer.DrawText(graphics, control.Text, control.Font, new Rectangle(Point.Empty, textSize), Color.Black, flags);
        }

        static Rectangle FindColorBounds(Bitmap bitmap, Rectangle area, Color color)
        {
            Rectangle bounds = Rectangle.Empty;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    if (bitmap.GetPixel(x, y).ToArgb() == color.ToArgb())
                    {
                        Rectangle pixel = new(x, y, 1, 1);
                        bounds = bounds.IsEmpty ? pixel : Rectangle.Union(bounds, pixel);
                    }
                }
            }

            return bounds;
        }

        Rectangle referenceText = FindColorBounds(reference, new Rectangle(Point.Empty, textSize), Color.Black);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        ContentAlignment checkAlign = control is CheckBox checkBox
            ? checkBox.RtlTranslatedCheckAlign
            : ((RadioButton)control).RtlTranslatedCheckAlign;
        Rectangle contentArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            checkAlign,
            metrics);
        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Rectangle imageBounds = FindColorBounds(rendered, contentArea, Color.Magenta);
        Rectangle textBounds = FindColorBounds(rendered, contentArea, Color.Black);
        Assert.False(referenceText.IsEmpty);
        Assert.False(imageBounds.IsEmpty);
        Assert.True(HasCompleteCaption(control, rendered, contentArea, out string diagnostic), diagnostic);
        bool imageBeforeText = (relation == TextImageRelation.ImageBeforeText) != (rightToLeft == RightToLeft.Yes);
        int gap = imageBeforeText ? textBounds.Left - imageBounds.Right : imageBounds.Left - textBounds.Right;
        int glyphMargin = imageBeforeText ? referenceText.Left : textSize.Width - referenceText.Right;
        Assert.True(gap >= glyphMargin + 2, $"Visible gap {gap}; glyph margin {glyphMargin}.");
    }

    [WinFormsTheory]
    [InlineData(false, TextImageRelation.ImageAboveText)]
    [InlineData(false, TextImageRelation.TextAboveImage)]
    [InlineData(true, TextImageRelation.ImageAboveText)]
    [InlineData(true, TextImageRelation.TextAboveImage)]
    public void ToggleSwitch_ConstrainedHeight_ImageTextSpacingNotLessThanClassic(
        bool radioButton,
        TextImageRelation relation)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(240, 200);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Magenta);
        }

        (int Gap, Rectangle Image, Rectangle Caption) MeasureGap(VisualStylesMode mode)
        {
            using ButtonBase control = radioButton
                ? new RadioButton { Appearance = Appearance.ToggleSwitch }
                : new CheckBox { Appearance = Appearance.ToggleSwitch };
            control.VisualStylesMode = mode;
            control.BackColor = Color.White;
            control.ForeColor = Color.Black;
            control.AutoSize = false;
            control.Size = new Size(440, 68);
            control.Image = image;
            control.ImageAlign = ContentAlignment.MiddleCenter;
            control.Text = "Toggle switch image test";
            control.TextAlign = ContentAlignment.MiddleCenter;
            control.TextImageRelation = relation;

            using Bitmap rendered = new(control.Width, control.Height);
            control.DrawToBitmap(rendered, control.ClientRectangle);
            Rectangle imageBounds = Rectangle.Empty;
            Rectangle captionBounds = Rectangle.Empty;
            for (int y = 0; y < rendered.Height; y++)
            {
                for (int x = 40; x < rendered.Width; x++)
                {
                    int pixel = rendered.GetPixel(x, y).ToArgb();
                    Rectangle point = new(x, y, 1, 1);
                    if (pixel == Color.Magenta.ToArgb())
                    {
                        imageBounds = imageBounds.IsEmpty ? point : Rectangle.Union(imageBounds, point);
                    }
                    else if (pixel == Color.Black.ToArgb())
                    {
                        captionBounds = captionBounds.IsEmpty ? point : Rectangle.Union(captionBounds, point);
                    }
                }
            }

            Assert.False(imageBounds.IsEmpty);
            Assert.False(captionBounds.IsEmpty);
            int gap = relation == TextImageRelation.ImageAboveText
                ? captionBounds.Top - imageBounds.Bottom
                : imageBounds.Top - captionBounds.Bottom;
            return (gap, imageBounds, captionBounds);
        }

        var classic = MeasureGap(VisualStylesMode.Classic);
        var modern = MeasureGap(VisualStylesMode.Net11);
        Assert.True(classic.Gap >= 0);
        Assert.True(modern.Gap >= classic.Gap, $"Classic: {classic}; modern: {modern}.");
    }

    [WinFormsFact]
    public void ToggleSwitch_CaptionComparison_RejectsMissingGlyphPixel()
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using CheckBox control = new()
        {
            Appearance = Appearance.ToggleSwitch,
            BackColor = Color.White,
            ForeColor = Color.Black,
            Size = new Size(450, 80),
            Text = "Toggle caption",
            VisualStylesMode = VisualStylesMode.Net11
        };
        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        Rectangle textArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            control.RtlTranslatedCheckAlign,
            metrics);
        Assert.True(HasCompleteCaption(control, rendered, textArea, out string diagnostic), diagnostic);

        Point? pixelToRemove = null;
        bool foundAntialiasedPixel = false;
        for (int y = textArea.Top; y < textArea.Bottom && !foundAntialiasedPixel; y++)
        {
            for (int x = textArea.Left; x < textArea.Right; x++)
            {
                int pixel = rendered.GetPixel(x, y).ToArgb();
                if (pixel != Color.White.ToArgb())
                {
                    pixelToRemove = new Point(x, y);
                    if (pixel != Color.Black.ToArgb())
                    {
                        foundAntialiasedPixel = true;
                        break;
                    }
                }
            }
        }

        Assert.True(pixelToRemove.HasValue, "The caption must contain a visible glyph pixel.");
        rendered.SetPixel(pixelToRemove.Value.X, pixelToRemove.Value.Y, Color.White);
        Assert.False(HasCompleteCaption(control, rendered, textArea, out _));
    }

    [WinFormsTheory]
    [InlineData(false, TextImageRelation.ImageAboveText, false)]
    [InlineData(false, TextImageRelation.TextAboveImage, false)]
    [InlineData(false, TextImageRelation.ImageBeforeText, false)]
    [InlineData(false, TextImageRelation.TextBeforeImage, false)]
    [InlineData(true, TextImageRelation.ImageAboveText, false)]
    [InlineData(true, TextImageRelation.TextAboveImage, false)]
    [InlineData(true, TextImageRelation.ImageBeforeText, false)]
    [InlineData(true, TextImageRelation.TextBeforeImage, false)]
    [InlineData(false, TextImageRelation.ImageAboveText, true)]
    [InlineData(false, TextImageRelation.TextAboveImage, true)]
    [InlineData(false, TextImageRelation.ImageBeforeText, true)]
    [InlineData(false, TextImageRelation.TextBeforeImage, true)]
    [InlineData(true, TextImageRelation.ImageAboveText, true)]
    [InlineData(true, TextImageRelation.TextAboveImage, true)]
    [InlineData(true, TextImageRelation.ImageBeforeText, true)]
    [InlineData(true, TextImageRelation.TextBeforeImage, true)]
    public void ToggleSwitch_AutoSize_RendersFullImageAndCaptionInRelationOrder(
        bool radioButton,
        TextImageRelation relation,
        bool useMinimumSize)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap image = new(213, 148);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Magenta);
        }

        using ButtonBase control = radioButton
            ? new RadioButton { Appearance = Appearance.ToggleSwitch }
            : new CheckBox { Appearance = Appearance.ToggleSwitch };
        control.VisualStylesMode = VisualStylesMode.Net11;
        control.BackColor = Color.White;
        control.ForeColor = Color.Black;
        control.AutoSize = true;
        if (useMinimumSize)
        {
            control.MinimumSize = new Size(350, 185);
        }

        control.Image = image;
        control.ImageAlign = ContentAlignment.MiddleCenter;
        control.Text = "Toggle";
        control.TextAlign = ContentAlignment.MiddleCenter;
        control.TextImageRelation = relation;

        using Form parent = new();
        parent.Controls.Add(control);
        parent.CreateControl();
        control.CreateControl();
        Assert.True(control.AutoSize);
        Size preferredSize = control.GetPreferredSize(Size.Empty);
        if (useMinimumSize)
        {
            Assert.True(control.Width >= control.MinimumSize.Width);
            Assert.True(control.Height >= control.MinimumSize.Height);
            Assert.True(control.Width >= preferredSize.Width);
            Assert.True(control.Height >= preferredSize.Height);
        }
        else
        {
            Assert.Equal(preferredSize, control.Size);
        }

        using Bitmap rendered = new(control.Width, control.Height);
        control.DrawToBitmap(rendered, control.ClientRectangle);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        Rectangle textArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            control,
            ContentAlignment.MiddleLeft,
            metrics);
        Rectangle imageBounds = Rectangle.Empty;
        Rectangle textBounds = Rectangle.Empty;
        int imagePixels = 0;
        for (int y = textArea.Top; y < textArea.Bottom; y++)
        {
            for (int x = textArea.Left; x < textArea.Right; x++)
            {
                int pixel = rendered.GetPixel(x, y).ToArgb();
                Rectangle pixelBounds = new(x, y, 1, 1);
                if (pixel == Color.Magenta.ToArgb())
                {
                    imagePixels++;
                    imageBounds = imageBounds.IsEmpty ? pixelBounds : Rectangle.Union(imageBounds, pixelBounds);
                }
                else if (pixel == Color.Black.ToArgb())
                {
                    textBounds = textBounds.IsEmpty ? pixelBounds : Rectangle.Union(textBounds, pixelBounds);
                }
            }
        }

        Assert.False(textBounds.IsEmpty);
        Assert.Equal(image.Size, imageBounds.Size);
        Assert.Equal(image.Width * image.Height, imagePixels);
        Assert.True(HasCompleteCaption(control, rendered, textArea, out string diagnostic), diagnostic);

        Assert.True(relation switch
        {
            TextImageRelation.ImageAboveText => imageBounds.Bottom <= textBounds.Top,
            TextImageRelation.TextAboveImage => textBounds.Bottom <= imageBounds.Top,
            TextImageRelation.ImageBeforeText => imageBounds.Right <= textBounds.Left,
            TextImageRelation.TextBeforeImage => textBounds.Right <= imageBounds.Left,
            _ => false
        }, $"Incorrect image/text order for {relation}: image {imageBounds}, text {textBounds}.");

        if (relation == TextImageRelation.TextAboveImage)
        {
            Assert.True(imageBounds.Top - textBounds.Bottom >= 2);
        }
    }

    public static IEnumerable<object[]> RenderingMatrixData()
    {
        foreach (FlatStyle flatStyle in Enum.GetValues<FlatStyle>())
        {
            foreach (Appearance appearance in Enum.GetValues<Appearance>())
            {
                yield return [flatStyle, appearance, VisualStylesMode.Inherit];
                yield return [flatStyle, appearance, VisualStylesMode.Classic];
                yield return [flatStyle, appearance, VisualStylesMode.Disabled];
                yield return [flatStyle, appearance, VisualStylesMode.Net11];
                yield return [flatStyle, appearance, VisualStylesMode.Latest];
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(RenderingMatrixData))]
    public void CheckBox_RenderingMatrix_DoesNotThrow(
        FlatStyle flatStyle,
        Appearance appearance,
        VisualStylesMode visualStylesMode)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using CheckBox checkBox = new()
        {
            Appearance = appearance,
            FlatStyle = flatStyle,
            Size = new Size(140, 36),
            Text = "Matrix",
            VisualStylesMode = visualStylesMode
        };
        checkBox.CreateControl();
        using Bitmap bitmap = new(
            checkBox.Width,
            checkBox.Height);

        _ = checkBox.DownChangeRectangle;
        _ = checkBox.OverChangeRectangle;
        checkBox.DrawToBitmap(
            bitmap,
            new Rectangle(Point.Empty, checkBox.Size));
        PInvokeCore.SendMessage(
            checkBox,
            PInvokeCore.WM_LBUTTONDOWN,
            (WPARAM)LeftMouseButtonKeyState,
            LPARAM.MAKELPARAM(5, 5));
        PInvokeCore.SendMessage(
            checkBox,
            PInvokeCore.WM_LBUTTONUP,
            0,
            LPARAM.MAKELPARAM(5, 5));
    }

    [WinFormsTheory]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void CheckBox_ToggleSwitch_FontSize_DerivesPreferredGeometry(float fontSize)
    {
        using Font font = new(Control.DefaultFont.FontFamily, fontSize);
        using CheckBox checkBox = new()
        {
            VisualStylesMode = VisualStylesMode.Net11,
            Appearance = Appearance.ToggleSwitch,
            Font = font,
            Text = "Toggle",
            Padding = new Padding(2)
        };

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(checkBox);
        int expectedHeight = Math.Max(
            checkBox.LogicalToDeviceUnits(13),
            (int)(font.Height * 0.9f));

        Assert.Equal(expectedHeight, metrics.SwitchHeight);
        Assert.Equal(2 * expectedHeight, metrics.SwitchWidth);
        Assert.True(metrics.HoverThumbDiameter > metrics.ThumbDiameter);
        Assert.Equal(metrics.GetPreferredSize(checkBox), checkBox.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_TightHeight_ZeroTextImageInset_IncreasesTextBounds()
    {
        using Bitmap image = new(16, 11);
        using CheckBox checkBox = new()
        {
            Appearance = Appearance.ToggleSwitch,
            Image = image,
            ImageAlign = ContentAlignment.MiddleCenter,
            Size = new Size(450, Control.DefaultFont.Height),
            Text = "Toggle caption",
            TextImageRelation = TextImageRelation.ImageBeforeText,
            VisualStylesMode = VisualStylesMode.Net11
        };

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(checkBox);
        Rectangle textArea = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            checkBox,
            checkBox.RtlTranslatedCheckAlign,
            metrics);
        ButtonInternal.ButtonBaseAdapter.LayoutOptions layoutOptions =
            ButtonInternal.ButtonBaseAdapter.CommonLayout(
                textArea,
                Padding.Empty,
                isDefault: false,
                checkBox.Font,
                checkBox.Text,
                checkBox.Enabled,
                checkBox.TextAlign,
                checkBox.RightToLeft);
        layoutOptions.BorderSize = 0;
        layoutOptions.PaddingSize = 0;
        layoutOptions.MaxFocus = false;
        layoutOptions.GrowBorderBy1PxWhenDefault = false;
        layoutOptions.ImageSize = image.Size;
        layoutOptions.ImageAlign = checkBox.ImageAlign;
        layoutOptions.TextImageRelation = checkBox.TextImageRelation;
        layoutOptions.GdiTextFormatFlags =
            Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextFormatFlags(checkBox);
        layoutOptions.DotNetOneButtonCompat = false;
        layoutOptions.ClipImagesToClient = true;

        layoutOptions.TextImageInset = 2;
        int defaultTextHeight = layoutOptions.Layout().TextBounds.Height;
        layoutOptions.TextImageInset = 0;
        int zeroInsetTextHeight = layoutOptions.Layout().TextBounds.Height;

        Assert.True(zeroInsetTextHeight > defaultTextHeight);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_LargeFont_ReservesTenPercentHoverGrowth()
    {
        using Font font = new(Control.DefaultFont.FontFamily, 72f);
        using CheckBox checkBox = new()
        {
            Appearance = Appearance.ToggleSwitch,
            Font = font,
            VisualStylesMode = VisualStylesMode.Net11
        };

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(checkBox);
        float growth = metrics.HoverThumbDiameter / (float)metrics.ThumbDiameter;

        Assert.InRange(growth, 1.08f, 1.12f);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_PreferredSize_UseMnemonicFalse_MeasuresLiteralAmpersand()
    {
        using CheckBox literalAmpersand = new()
        {
            Appearance = Appearance.ToggleSwitch,
            FlatStyle = FlatStyle.Standard,
            Text = "A&B",
            UseMnemonic = false,
            VisualStylesMode = VisualStylesMode.Net11
        };
        using CheckBox escapedMnemonic = new()
        {
            Appearance = Appearance.ToggleSwitch,
            FlatStyle = FlatStyle.Standard,
            Text = "A&&B",
            UseMnemonic = true,
            VisualStylesMode = VisualStylesMode.Net11
        };

        Assert.Equal(
            escapedMnemonic.GetPreferredSize(Size.Empty),
            literalAmpersand.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void CheckBox_Appearance_ToggleSwitch_RoundTrips()
    {
        using CheckBox checkBox = new() { Appearance = Appearance.ToggleSwitch };

        Assert.Equal(Appearance.ToggleSwitch, checkBox.Appearance);
    }

    [WinFormsTheory]
    [InlineData(VisualStylesMode.Net11)]
    [InlineData(VisualStylesMode.Latest)]
    public void CheckBox_ToggleSwitch_WithModernVisualStyles_HasPositivePreferredSize(VisualStylesMode visualStylesMode)
    {
        using CheckBox checkBox = new()
        {
            VisualStylesMode = visualStylesMode,
            Appearance = Appearance.ToggleSwitch,
            Text = "Toggle"
        };

        Size preferred = checkBox.GetPreferredSize(Size.Empty);

        Assert.True(preferred.Width > 0);
        Assert.True(preferred.Height > 0);
    }

    [WinFormsTheory]
    [InlineData(VisualStylesMode.Classic)]
    [InlineData(VisualStylesMode.Disabled)]
    public void CheckBox_ToggleSwitch_WithoutModernVisualStyles_UsesClassicPreferredSize(VisualStylesMode visualStylesMode)
    {
        using CheckBox classicCheckBox = new()
        {
            VisualStylesMode = visualStylesMode,
            Appearance = Appearance.Normal,
            Text = "Toggle"
        };

        using CheckBox toggleSwitchCheckBox = new()
        {
            VisualStylesMode = visualStylesMode,
            Appearance = Appearance.ToggleSwitch,
            Text = "Toggle"
        };

        Assert.Equal(
            classicCheckBox.GetPreferredSize(Size.Empty),
            toggleSwitchCheckBox.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_CheckedRoundTrips()
    {
        using CheckBox checkBox = new()
        {
            VisualStylesMode = VisualStylesMode.Net11,
            Appearance = Appearance.ToggleSwitch
        };

        Assert.False(checkBox.Checked);

        checkBox.Checked = true;
        Assert.True(checkBox.Checked);
        Assert.Equal(CheckState.Checked, checkBox.CheckState);

        checkBox.Checked = false;
        Assert.False(checkBox.Checked);
        Assert.Equal(CheckState.Unchecked, checkBox.CheckState);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_CheckStateChanged_Raised()
    {
        using CheckBox checkBox = new()
        {
            VisualStylesMode = VisualStylesMode.Net11,
            Appearance = Appearance.ToggleSwitch
        };

        int callCount = 0;
        checkBox.CheckStateChanged += (s, e) => callCount++;

        checkBox.CheckState = CheckState.Checked;
        Assert.Equal(1, callCount);

        // Setting the same value does not raise the event.
        checkBox.CheckState = CheckState.Checked;
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_ThreeState_PreservesClassicCheckStateBehavior()
    {
        using CheckBox checkBox = new()
        {
            VisualStylesMode = VisualStylesMode.Net11,
            Appearance = Appearance.ToggleSwitch,
            ThreeState = true
        };

        checkBox.CheckState = CheckState.Indeterminate;

        Assert.Equal(CheckState.Indeterminate, checkBox.CheckState);
        Assert.True(checkBox.GetPreferredSize(Size.Empty).Width > 0);
    }

    [WinFormsFact]
    public void CheckBox_VisualStylesMode_DefaultIsAmbient()
    {
        using CheckBox checkBox = new();

        Assert.Equal(VisualStylesMode.Inherit, checkBox.VisualStylesMode);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckBox_ToggleSwitch_TransparentBackColor_DoesNotThrow(bool useBackgroundImage)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using Bitmap backgroundImage = new(10, 10);
        using Panel parent = new() { BackColor = Color.LightBlue, Size = new Size(200, 100) };
        using CheckBox checkBox = new()
        {
            Parent = parent,
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11,
            BackColor = Color.Transparent,
            BackgroundImage = useBackgroundImage ? backgroundImage : null,
            Size = new Size(140, 36),
            Text = "Matrix"
        };
        parent.CreateControl();
        using Bitmap bitmap = new(checkBox.Width, checkBox.Height);

        checkBox.DrawToBitmap(bitmap, new Rectangle(Point.Empty, checkBox.Size));
    }
}
