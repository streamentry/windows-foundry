using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ScreenClip.Core;
using Windows.ApplicationModel.DataTransfer;

namespace ScreenClip.App;

public sealed partial class MainWindow : Window
{
    private string? preview;
    public MainWindow() => InitializeComponent();
    private void Edited(object sender, TextChangedEventArgs e)
    {
        preview = null;
        if (Copy is not null) Copy.IsEnabled = false;
        if (Output is not null) Output.Text = "";
    }
    private void PreviewClicked(object sender, RoutedEventArgs e)
    {
        preview = null; Copy.IsEnabled = false; Output.Text = "";
        try
        {
            preview = BugReport.Markdown(new(ReportTitle.Text, Steps.Text, Expected.Text, Actual.Text, EnvironmentText.Text));
            Output.Text = preview;
            Status.Text = "Review the report for private information before copying.";
            Copy.IsEnabled = true;
        }
        catch (ArgumentException ex) { Status.Text = ex.Message; }
    }
    private void CopyClicked(object sender, RoutedEventArgs e)
    {
        if (preview is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(preview);
            Clipboard.SetContent(data);
            Status.Text = "Report copied. Share only with the intended recipient.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }
}
