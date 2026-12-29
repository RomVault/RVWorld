using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using RomVaultCore;
using System;

namespace RomVaultAv.Views;

public class ErrorReportView : Window
{
    public ErrorReportView(string message)
    {
        Title = "RomVault Error report";
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://RomVaultAv/Assets/chip.ico")));
        Width = 589;
        Height = 583;
        MinWidth = 400;
        MinHeight = 300;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var errorText = new TextBox
        {
            Text = message,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(errorText, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(errorText, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);

        var status = new TextBlock
        {
            Text = Settings.rvSettings?.DoNotReportFeedback == true
                ? "You have opted out of sending this Crash Report"
                : "Sending Error Message to RomVault.Com",
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        var exit = new Button { Content = "Exit", Width = 117, HorizontalContentAlignment = HorizontalAlignment.Center };
        exit.Click += (_, _) => Environment.Exit(0);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(exit, 1);
        footer.Children.Add(status);
        footer.Children.Add(exit);

        var content = new Grid { Margin = new Thickness(12), RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 6 };
        Grid.SetRow(footer, 1);
        content.Children.Add(errorText);
        content.Children.Add(footer);
        Content = content;
    }
}
