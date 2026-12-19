using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;
using ReferenceCounter.Core;

namespace ReferenceCounter.App;

public sealed partial class MainWindow : Window
{
    // Strings come from Strings/<language>/Resources.resw, chosen by the Windows display language with en-US fallback.
    private static readonly ResourceLoader Strings = new();

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Title = Strings.GetString("WindowTitle");
        ShowCount();
    }

    private void InputChanged(object sender, TextChangedEventArgs args) => ShowCount();

    private void ShowCount()
    {
        if (Result is not null)
            Result.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.GetString("ResultFormat"), TextCounter.Count(Input?.Text ?? ""));
    }
}
