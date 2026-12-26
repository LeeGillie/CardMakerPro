using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CardMakerPro.Views;

public sealed class SplashWindow : Window
{
    public SplashWindow()
    {
        Title = "Card Maker Pro";
        Icon = Ui.Icon;
        Width = 960; Height = 540;
        SystemDecorations = SystemDecorations.None; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new Grid
        {
            Children =
            {
                new Image { Source = Ui.Picture(AppState.Asset("Assets.splash.jpg")), Stretch = Stretch.UniformToFill },
                new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14),
                    Background = Ui.Brush("#B0000000"), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 3),
                    Child = new TextBlock { Text = $"Version {BuildInfo.Version}  ·  {BuildInfo.BuildDate}", FontSize = 12, Foreground = Ui.Brush("#E0E6F0") },
                },
            },
        };
    }
}
