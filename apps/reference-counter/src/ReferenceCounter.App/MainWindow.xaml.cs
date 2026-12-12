using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ReferenceCounter.Core;

namespace ReferenceCounter.App;

public sealed partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void InputChanged(object sender, TextChangedEventArgs args)
    {
        if (Result is not null)
            Result.Text = $"{TextCounter.Count(Input.Text):N0} characters";
    }
}
