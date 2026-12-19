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
        <Grid ColumnSpacing="12">
            <Grid.ColumnDefinitions><ColumnDefinition Width="*" /><ColumnDefinition Width="Auto" /></Grid.ColumnDefinitions>
            <TextBlock x:Uid="Heading" Style="{StaticResource TitleTextBlockStyle}" />
            <Button x:Name="SettingsButton" x:Uid="SettingsButton" Grid.Column="1" VerticalAlignment="Top">
                <Button.Flyout>
                    <Flyout>
                        <StackPanel MaxWidth="360" Spacing="8">
                            <ToggleSwitch x:Name="ShareUsageToggle" x:Uid="ShareUsageToggle" />
                            <TextBlock x:Uid="ShareUsageNote" TextWrapping="Wrap" Style="{StaticResource CaptionTextBlockStyle}" />
                            <HyperlinkButton x:Uid="PrivacyLink" NavigateUri="https://runlumi.app/windows/privacy/" Padding="0" />
                        </StackPanel>
                    </Flyout>
                </Button.Flyout>
                <SymbolIcon Symbol="Setting" />
            </Button>
        </Grid>
        <TextBox x:Name="Input" x:Uid="Input" Grid.Row="1" AcceptsReturn="True"
                 TextWrapping="Wrap" TextChanged="InputChanged" />
        <TextBlock x:Name="Result" Grid.Row="2"
                   AutomationProperties.LiveSetting="Polite" />
    </Grid>
</Window>
