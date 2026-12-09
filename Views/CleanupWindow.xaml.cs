using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using RemoVix.Models;
using RemoVix.Services;

namespace RemoVix.Views;

public partial class CleanupWindow : Window
{
    public ObservableCollection<LeftoverItem> Items { get; }

    private readonly InstalledApplication _app;

    public CleanupWindow(InstalledApplication app, List<LeftoverItem> items)
    {
        InitializeComponent();
        _app = app;
        Items = new ObservableCollection<LeftoverItem>(items);
        DataContext = this;
        RunAppName.Text = app.DisplayName;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var selected = Items.Count(i => i.IsSelected);
        TxtStatus.Text = $"{selected} of {Items.Count} selected";
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var i in Items) i.IsSelected = true;
        Grid.Items.Refresh();
        UpdateStatus();
    }

    private void SelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var i in Items) i.IsSelected = false;
        Grid.Items.Refresh();
        UpdateStatus();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        var selected = Items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Nothing is selected.", "RemoVix",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Remove {selected.Count} item(s)?\n\nFiles and folders are moved to the RemoVix backup folder, not permanently deleted. Registry keys are exported to .reg files first.",
            "Confirm cleanup",
            MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        var result = CleanupService.Remove(selected, _app.DisplayName);

        var msg = $"Removed: {result.Removed}\nSkipped: {result.Skipped}\nFailed: {result.Failed}";
        if (result.Errors.Count > 0)
            msg += "\n\nErrors:\n" + string.Join("\n", result.Errors.Take(10));

        MessageBox.Show(msg, "Cleanup result", MessageBoxButton.OK, MessageBoxImage.Information);

        foreach (var item in selected)
            Items.Remove(item);

        UpdateStatus();
    }
}