using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using ScreenClip.Core;
using Windows.Foundation;

namespace ScreenClip.App;

/// <summary>Drag on the captured image to hide an area. Each drag adds a line to the Areas text box, which stays the source of truth.</summary>
public sealed partial class MainWindow
{
    private Point? dragStart;
    private Rectangle? selection;

    private void ShowCapture()
    {
        if (captured is null) return;
        // Show the capture opaque; the saved image is built from the original buffer, not from this preview.
        byte[] shown = (byte[])captured.Clone();
        for (int i = 3; i < shown.Length; i += 4) shown[i] = 255;
        var bitmap = new WriteableBitmap(capturedWidth, capturedHeight);
        using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(shown, 0, shown.Length);
        bitmap.Invalidate();
        Shot.Source = bitmap;
        PreviewArea.Visibility = Visibility.Visible;
        DrawAreas();
    }

    private void ShotSizeChanged(object sender, SizeChangedEventArgs e) => DrawAreas();
    private void MasksChanged(object sender, TextChangedEventArgs e) => DrawAreas();

    private void AreaPressed(object sender, PointerRoutedEventArgs e)
    {
        if (captured is null) return;
        DrawAreas(); // clears any selection left by a drag that never got its release
        dragStart = e.GetCurrentPoint(MaskLayer).Position;
        MaskLayer.CapturePointer(e.Pointer);
        selection = new Rectangle { Stroke = new SolidColorBrush(Colors.OrangeRed), StrokeThickness = 2, StrokeDashArray = [3, 2] };
        MaskLayer.Children.Add(selection);
        e.Handled = true;
    }

    private void AreaMoved(object sender, PointerRoutedEventArgs e)
    {
        if (dragStart is not Point start || selection is null) return;
        var now = Clamp(e.GetCurrentPoint(MaskLayer).Position);
        Canvas.SetLeft(selection, Math.Min(start.X, now.X)); Canvas.SetTop(selection, Math.Min(start.Y, now.Y));
        selection.Width = Math.Abs(now.X - start.X); selection.Height = Math.Abs(now.Y - start.Y);
    }

    private void AreaReleased(object sender, PointerRoutedEventArgs e)
    {
        if (dragStart is not Point start) return;
        var end = Clamp(e.GetCurrentPoint(MaskLayer).Position);
        dragStart = null; selection = null;
        var area = Redaction.FromDrag(start.X, start.Y, end.X, end.Y, Shot.ActualWidth, Shot.ActualHeight, capturedWidth, capturedHeight);
        if (area is MaskRect m)
        {
            string text = Masks.Text.TrimEnd('\r', '\n', ' ');
            Masks.Text = (text.Length == 0 ? "" : text + "\r") + Redaction.Format(m);
            Status.Text = $"Hidden area added: {m.Width}×{m.Height} pixels at {m.X}, {m.Y}.";
        }
        else DrawAreas();
    }

    private void AreaCanceled(object sender, PointerRoutedEventArgs e) { dragStart = null; selection = null; DrawAreas(); }

    private void UndoAreaClicked(object sender, RoutedEventArgs e)
    {
        var lines = Masks.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToList();
        if (lines.Count == 0) return;
        lines.RemoveAt(lines.Count - 1);
        Masks.Text = string.Join('\r', lines);
        Status.Text = "Last area removed.";
    }

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, Shot.ActualWidth), Math.Clamp(p.Y, 0, Shot.ActualHeight));

    /// <summary>Draws each area as it will be saved: solid black.</summary>
    private void DrawAreas()
    {
        if (MaskLayer is null || UndoArea is null) return;
        MaskLayer.Children.Clear();
        UndoArea.IsEnabled = Masks.Text.Trim().Length > 0;
        if (captured is null || Shot.ActualWidth <= 0) return;
        IReadOnlyList<MaskRect> masks;
        try { masks = Redaction.ParseMasks(Masks.Text, capturedWidth, capturedHeight); }
        catch (ArgumentException ex) { Status.Text = ex.Message; return; }
        double scale = Shot.ActualWidth / capturedWidth;
        foreach (var m in masks)
        {
            var box = new Rectangle { Fill = new SolidColorBrush(Colors.Black), Width = m.Width * scale, Height = m.Height * scale };
            Canvas.SetLeft(box, m.X * scale); Canvas.SetTop(box, m.Y * scale);
            MaskLayer.Children.Add(box);
        }
    }
}
