using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BlankLink.Client;

public partial class PhotoGallery
{
    // One retained thumbnail uses the main wallpaper clock. There is no timer,
    // worker or high-resolution decode per tile. Wait for the pointer to settle.
    FrameworkElement? hoverElement;
    PhotoTile? hoverTile;
    long hoverStart;
    double nextPaint;
    DrawingGroup? movingDetails;
    PhotoLayer[] hoverLayers = [];

    void EnterTile(object sender, MouseEventArgs args) => BeginHover((FrameworkElement)sender);

    void LeaveTile(object sender, MouseEventArgs args)
    {
        if (ReferenceEquals(sender, hoverElement)) ClearHover();
    }

    void RecycledTile(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (ReferenceEquals(sender, hoverElement)) ClearHover();
        if (sender is FrameworkElement { IsMouseOver: true } element) BeginHover(element);
    }

    internal void BeginHover(FrameworkElement tile)
    {
        ClearHover();
        if (released || tile.DataContext is not PhotoTile item) return;
        hoverElement = tile;
        hoverTile = item;
        hoverStart = Stopwatch.GetTimestamp();
        nextPaint = .18;
    }

    internal void ClearHover()
    {
        hoverTile?.SetPreview(null);
        hoverTile = null;
        hoverElement = null;
        movingDetails = null;
        hoverLayers = [];
    }

    internal void AdvanceHover()
    {
        if (hoverTile == null) return;
        double t = Stopwatch.GetElapsedTime(hoverStart).TotalSeconds;
        if (t < nextPaint) return;
        nextPaint = t + .085;
        if (movingDetails == null)
        {
            var photo = hoverTile.Photo;
            var bounds = new Rect(0, 0, PhotoStage.SceneWidth, PhotoStage.SceneHeight);
            var view = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };
            view.Children.Add(new ImageDrawing(photo.Thumbnail, bounds));
            movingDetails = new DrawingGroup();
            view.Children.Add(movingDetails);
            hoverLayers = photo.Layers.Select((cue, i) => new PhotoLayer(cue, photo.Id * 157 + i)).ToArray();
            hoverTile.SetPreview(new DrawingImage(view));
        }
        using var dc = movingDetails.Open();
        foreach (var layer in hoverLayers) layer.Draw(dc, t);
    }
}
