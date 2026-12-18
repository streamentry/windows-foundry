<Window
    x:Class="__PASCAL__.App.MainWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Grid Padding="24" RowSpacing="12">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock x:Uid="Heading" Style="{StaticResource TitleTextBlockStyle}" />
        <TextBox x:Name="Input" x:Uid="Input" Grid.Row="1" AcceptsReturn="True"
                 TextWrapping="Wrap" TextChanged="InputChanged" />
        <TextBlock x:Name="Result" Grid.Row="2"
                   AutomationProperties.LiveSetting="Polite" />
    </Grid>
</Window>
