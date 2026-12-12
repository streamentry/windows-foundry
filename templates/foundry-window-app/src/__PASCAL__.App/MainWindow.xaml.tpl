<Window
    x:Class="__PASCAL__.App.MainWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    Title="__NAME_XML__">
    <Grid Padding="24" RowSpacing="12">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock Text="Text counter" Style="{StaticResource TitleTextBlockStyle}" />
        <TextBox x:Name="Input" Grid.Row="1" Header="Text" AcceptsReturn="True"
                 TextWrapping="Wrap" TextChanged="InputChanged" />
        <TextBlock x:Name="Result" Grid.Row="2" Text="0 characters"
                   AutomationProperties.LiveSetting="Polite" />
    </Grid>
</Window>
