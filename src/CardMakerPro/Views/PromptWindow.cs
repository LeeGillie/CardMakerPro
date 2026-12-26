using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CardMakerPro.Views;

/// <summary>The request to paste into ChatGPT, built from a few choices and editable before copying.</summary>
public sealed class PromptWindow : Window
{
    public PromptWindow()
    {
        Title = "Art prompt – Card Maker Pro";
        Icon = Ui.Icon;
        Width = 640; SizeToContent = SizeToContent.Height; MinWidth = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var subject = new TextBox { Watermark = "for example: a bald eagle in flight over snowy mountains at night" }.Tip("Say what the picture should show. Leave it empty to fill it in later.");
        var room = new ComboBox { ItemsSource = new[] { "No room needed", "Room on the right", "Room on the left", "Room along the bottom", "Room along the top" }, SelectedIndex = 1, HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("Asks for a dark, empty area where the lettering will go.");
        var qr = new CheckBox { Content = "Leave a corner for a QR code" }.Tip("Asks for a plain dark patch in the lower left corner.");
        var text = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 170, FontSize = 14 }.Tip("The finished prompt. You can change it before copying.");
        var done = Ui.Text("", 13, Ui.Good);

        void Build()
        {
            string? r = room.SelectedIndex switch { 1 => "right half", 2 => "left half", 3 => "bottom third", 4 => "top third", _ => null };
            text.Text = ArtPrompt.Build(subject.Text, r, qr.IsChecked == true);
            done.Text = "";
        }
        subject.TextChanged += (_, _) => Build();
        room.SelectionChanged += (_, _) => Build();
        qr.IsCheckedChanged += (_, _) => Build();
        Build();

        var copy = Ui.Button("Copy", "Copy the prompt, ready to paste into ChatGPT.", async () =>
        {
            if (Clipboard is { } c) { await c.SetTextAsync(text.Text); done.Text = "Copied. Paste it into ChatGPT."; }
        }, accent: true);
        var open = Ui.Button("Open ChatGPT", "Open chatgpt.com in your web browser.", async () => { try { await Launcher.LaunchUriAsync(new Uri("https://chatgpt.com/")); } catch (Exception) { done.Text = "Could not open a browser."; } });
        var close = Ui.Button("Close", "Close this window.", Close);

        Content = Ui.Column(10,
            Ui.Text("What should the picture show?"), subject,
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 14, Children = { room, qr.At(0, 1) } },
            Ui.Text("Paste this into ChatGPT"), text,
            Ui.Hint("Save the picture it makes at full size (use its download button), then add it with “Add a picture”."),
            new DockPanel { Children = { Ui.Row(open, close, copy).DockTo(Dock.Right), done } }).Space(18, 16, 18, 16);
    }
}
