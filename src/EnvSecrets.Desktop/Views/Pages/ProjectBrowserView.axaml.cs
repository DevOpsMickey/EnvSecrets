using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace EnvSecrets.Desktop.Views.Pages;

/// <summary>Project, favorite, and recent lists. The data context is a project list.</summary>
public partial class ProjectBrowserView : UserControl
{
    /// <summary>Creates the view.</summary>
    public ProjectBrowserView()
    {
        InitializeComponent();
    }

    private void OnRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not ListBox list || !e.GetCurrentPoint(list).Properties.IsRightButtonPressed)
        {
            return;
        }

        if ((e.Source as Control)?.FindAncestorOfType<ListBoxItem>() is { DataContext: not null } item)
        {
            list.SelectedItem = item.DataContext;
        }
    }
}
